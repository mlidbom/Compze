using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Compze.Threading.ResourceAccess;

namespace Compze.DbPool.Service.InternalSpecifications.Network;

///<summary>A TCP proxy between this process's pools and a DbPool service, as a network between them: it forwards each connection to the<br/>
/// service, and can be told to lose the answers to requests, or to stop answering, as a network or a service in trouble would. The pools<br/>
/// reach the service through it at its <see cref="Address"/>.</summary>
sealed class AProxyInFrontOfTheService : IAsyncDisposable
{
   readonly TcpListener _listener = new(IPAddress.Loopback, 0);
   readonly IPEndPoint _service;
   readonly IThreadShared<Connections> _connections = IThreadShared.New(new Connections());
   CancellationTokenSource _stoppingToAccept = new();
   Task _accepting;

   internal AProxyInFrontOfTheService(IPEndPoint service)
   {
      _service = service;
      _listener.Start();
      _accepting = Task.Run(AcceptUntilItStopsAnsweringAsync);
   }

   internal IPEndPoint Address => (IPEndPoint)_listener.LocalEndpoint;

   ///<summary>How many answers it has lost.</summary>
   internal int AnswersLost => _connections.Locked(it => it.AnswersLost);

   ///<summary>From now on, it loses the answer of every other connection, starting with the next: it forwards the request to the service,<br/>
   /// takes the service's answer, and ends the connection to the pool without it.</summary>
   internal void LosesEveryOtherAnswer() => _connections.Locked(it => it.LosingEveryOtherAnswer = true);

   ///<summary>From now on, it answers nothing, as a service that hangs: it accepts no more connections, so that each waits, connected, in its<br/>
   /// listening socket's queue, its request unread. Needs no thread-pool thread meanwhile.</summary>
   internal async Task StopsAnsweringAsync()
   {
      await _stoppingToAccept.CancelAsync();
      await _accepting;
   }

   ///<summary>Answers again, after <see cref="StopsAnsweringAsync"/>: it accepts the connections that waited, and forwards them.</summary>
   internal void AnswersAgain()
   {
      _stoppingToAccept.Dispose();
      _stoppingToAccept = new CancellationTokenSource();
      _accepting = Task.Run(AcceptUntilItStopsAnsweringAsync);
   }

   async Task AcceptUntilItStopsAnsweringAsync()
   {
      try
      {
         while(true)
         {
            if(await TheNextConnectionAsync() is not {} pool) continue;
            _connections.Locked(it => it.Forwarding.Add(ForwardAsync(pool, it.LosesTheAnswerOfTheNext())));
         }
      }
      catch(OperationCanceledException) when(_stoppingToAccept.IsCancellationRequested) {}
   }

   ///<summary>The next connection of a pool, or null when the pool reset it while it waited to be accepted, as a pool does with a request it<br/>
   /// gave up on while the proxy answered nothing: on Windows, accepting it then fails, as the service's listener knows too.</summary>
   async Task<Socket?> TheNextConnectionAsync()
   {
      try
      {
         return await _listener.AcceptSocketAsync(_stoppingToAccept.Token);
      }
      catch(SocketException reset) when(reset.SocketErrorCode == SocketError.ConnectionReset)
      {
         return null;
      }
   }

   ///<summary>Forwards the pool's request to the service, and the service's answer to the pool, unless <paramref name="losesTheAnswer"/>: each<br/>
   /// a message of the DbPool service's protocol, its length in 4 bytes, big-endian, then that many bytes. It ends its connection to the<br/>
   /// service as the pools' client does, by aborting it once it has the answer, which the service waits for.</summary>
   async Task ForwardAsync(Socket pool, bool losesTheAnswer)
   {
      await using var poolsConnection = new NetworkStream(pool, ownsSocket: true);
      using var service = new Socket(SocketType.Stream, ProtocolType.Tcp);
      service.LingerState = new LingerOption(enable: true, seconds: 0);
      await service.ConnectAsync(_service);
      //A stream that owned the socket would shut it down as it is disposed, which ends the connection in the usual way, not by the abort.
      await using var servicesConnection = new NetworkStream(service, ownsSocket: false);
      try
      {
         await servicesConnection.WriteAsync(await TheMessageFromAsync(poolsConnection));
         var answer = await TheMessageFromAsync(servicesConnection);
         if(losesTheAnswer) _connections.Locked(it => it.AnswersLost++);
         else await poolsConnection.WriteAsync(answer);
      }
      catch(IOException) //A pool that gave up waiting, as while the proxy didn't answer, ended its connection: it gets no answer.
      {
      }
   }

   ///<summary>The next message <paramref name="from"/> sends, its length included.</summary>
   static async Task<byte[]> TheMessageFromAsync(Stream from)
   {
      var length = new byte[sizeof(int)];
      await from.ReadExactlyAsync(length);
      var message = new byte[sizeof(int) + BinaryPrimitives.ReadInt32BigEndian(length)];
      length.CopyTo(message, 0);
      await from.ReadExactlyAsync(message.AsMemory(sizeof(int)));
      return message;
   }

   public async ValueTask DisposeAsync()
   {
      await StopsAnsweringAsync();
      _listener.Dispose();
      await Task.WhenAll(_connections.Locked(it => it.Forwarding.ToList()));
      _stoppingToAccept.Dispose();
   }

   ///<summary>The connections it forwards, and which answers it loses.</summary>
   sealed class Connections
   {
      int _sinceItStartedLosing;

      internal List<Task> Forwarding { get; } = [];
      internal bool LosingEveryOtherAnswer { get; set; }
      internal int AnswersLost { get; set; }

      internal bool LosesTheAnswerOfTheNext() => LosingEveryOtherAnswer && _sinceItStartedLosing++ % 2 == 0;
   }
}
