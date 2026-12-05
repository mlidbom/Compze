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
            var pool = await _listener.AcceptSocketAsync(_stoppingToAccept.Token);
            _connections.Locked(it => it.Forwarding.Add(ForwardAsync(pool, it.LosesTheAnswerOfTheNext())));
         }
      }
      catch(OperationCanceledException) when(_stoppingToAccept.IsCancellationRequested) {}
   }

   ///<summary>Forwards the pool's request to the service, and the service's answer to the pool, unless <paramref name="losesTheAnswer"/>. The<br/>
   /// request is a message of the DbPool service's protocol: its length in 4 bytes, big-endian, then that many bytes. The service ends the<br/>
   /// connection once it has answered.</summary>
   async Task ForwardAsync(Socket pool, bool losesTheAnswer)
   {
      await using var poolsConnection = new NetworkStream(pool, ownsSocket: true);
      using var service = new TcpClient();
      await service.ConnectAsync(_service);
      await using var servicesConnection = service.GetStream();
      try
      {
         await ForwardTheRequestAsync(poolsConnection, servicesConnection);
         if(losesTheAnswer)
         {
            await servicesConnection.CopyToAsync(Stream.Null);
            _connections.Locked(it => it.AnswersLost++);
         } else
         {
            await servicesConnection.CopyToAsync(poolsConnection);
         }
      }
      catch(IOException) //A pool that gave up waiting, as while the proxy didn't answer, ended its connection: it gets no answer.
      {
      }
   }

   static async Task ForwardTheRequestAsync(Stream from, Stream to)
   {
      var length = new byte[sizeof(int)];
      await from.ReadExactlyAsync(length);
      var request = new byte[BinaryPrimitives.ReadInt32BigEndian(length)];
      await from.ReadExactlyAsync(request);
      await to.WriteAsync(length);
      await to.WriteAsync(request);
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
