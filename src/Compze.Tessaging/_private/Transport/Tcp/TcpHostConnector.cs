using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport.Tcp;

///<summary>Connects to the first address of a host that responds. The preferred address gets a head start, then the
/// other address family gets a chance while the first connect is still pending (RFC 8305).</summary>
///<remarks>Each handshake uses a blocking socket on a dedicated thread. On Unix, setting
/// <see cref="Socket.Blocking"/> back to true after a non-blocking connect leaves the native handle non-blocking.
/// A subsequent synchronous read could then wait for a thread-pool thread.</remarks>
sealed class TcpHostConnector
{
   static readonly WaitTimeout HeadStart = WaitTimeout.Milliseconds(250);
   readonly IAwaitableMonitor _outcomes = IAwaitableMonitor.New();
   readonly Queue<(Socket Socket, ExceptionDispatchInfo? Failure)> _finished = new();

   internal static Socket Connect(DnsEndPoint host, CancellationToken cancellationToken)
   {
      var connect = new TcpHostConnector();
      var addresses = connect.Resolve(host, cancellationToken);
      return connect.ConnectToFirstAvailableAddress(InterleaveAddressFamilies(addresses, host.Port), cancellationToken);
   }

   ///<summary>The synchronous OS lookup runs on its own thread so the caller can stop waiting, even during resolution.</summary>
   IPAddress[] Resolve(DnsEndPoint host, CancellationToken cancellationToken)
   {
      IPAddress[]? resolved = null;
      ExceptionDispatchInfo? failure = null;
      StartOnDedicatedThread(() => Dns.GetHostAddresses(host.Host, host.AddressFamily), addresses => resolved = addresses, failed => failure = failed);
      return _outcomes.ReadWhen(() => resolved != null || failure != null, () =>
      {
         failure?.Throw();
         return resolved is { Length: > 0 } ? resolved : throw new SocketException((int)SocketError.NoData);
      }, cancellationToken);
   }

   Socket ConnectToFirstAvailableAddress(Queue<IPEndPoint> addresses, CancellationToken cancellationToken)
   {
      var pending = new HashSet<Socket>();
      try
      {
         while(true)
         {
            cancellationToken.ThrowIfCancellationRequested();
            if(addresses.TryDequeue(out var address))
            {
               var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
               pending.Add(socket);
               StartOnDedicatedThread(() => { socket.Connect(address); return socket; },
                                      connected => _finished.Enqueue((connected, null)), failed => _finished.Enqueue((socket, failed)));
            }

            var nextAttemptDelay = addresses.Count == 0 ? WaitTimeout.Infinite : HeadStart;
            if(!_outcomes.TryUpdateWhen(() => _finished.Count != 0, _finished.Dequeue, out var finished, cancellationToken, nextAttemptDelay)) continue;
            cancellationToken.ThrowIfCancellationRequested();
            pending.Remove(finished.Socket);
            if(finished.Failure == null) return finished.Socket;
            finished.Socket.Dispose();
            if(finished.Failure.SourceException is not SocketException || (addresses.Count == 0 && pending.Count == 0)) finished.Failure.Throw();
         }
      }
      finally
      {
         foreach(var socket in pending) socket.Dispose();
      }
   }

   static Queue<IPEndPoint> InterleaveAddressFamilies(IPAddress[] addresses, int port)
   {
      var preferred = new Queue<IPAddress>(addresses.Where(it => it.AddressFamily == addresses[0].AddressFamily));
      var other = new Queue<IPAddress>(addresses.Where(it => it.AddressFamily != addresses[0].AddressFamily));
      var ordered = new Queue<IPEndPoint>();
      while(preferred.Count != 0 || other.Count != 0)
      {
         if(preferred.TryDequeue(out var first)) ordered.Enqueue(new IPEndPoint(first, port));
         if(other.TryDequeue(out var second)) ordered.Enqueue(new IPEndPoint(second, port));
      }
      return ordered;
   }

   ///<summary>Publishes the result, including a failure, under <see cref="_outcomes"/> so its synchronous waiter wakes.</summary>
   void StartOnDedicatedThread<T>(Func<T> operation, Action<T> succeeded, Action<ExceptionDispatchInfo> failed)
   {
      new Thread(() =>
      {
         T result;
         try { result = operation(); }
         //rationale:violation-approved:Magnus-2026-12-05: Propagate every failure of the DNS lookup or TCP handshake back to the connecting thread.
#pragma warning disable CA1031 // At the thread entry point every failure is captured for propagation on the connecting thread.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            _outcomes.Update(() => failed(ExceptionDispatchInfo.Capture(failure)));
            return;
         }
         _outcomes.Update(() => succeeded(result));
      }) { IsBackground = true, Name = "Compze TCP connect by host name" }.Start();
   }
}
