using System.Net;
using System.Net.Sockets;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.DbPool._internal.Tasks;

namespace Compze.DbPool.Service._private.Listening;

///<summary>Where the DbPool service takes the requests of the pools on the network: a TCP listener, each connection to which carries one<br/>
/// request and its answer (<see cref="DbPoolServiceWire"/>), which the listener has <see cref="_answer"/> give.</summary>
///<remarks>It stops in two steps, so that a request that waits at the service, as for a database, is answered as the service stops rather<br/>
/// than cut off: <see cref="StopAcceptingAsync"/>, then what answers the requests refuses those still waiting, then<br/>
/// <see cref="DisposeAsync"/> waits for the answers to go out.</remarks>
sealed class DbPoolServiceListener : IAsyncDisposable
{
   readonly TcpListener _listener;
   readonly Func<DbPoolServiceRequest, Task<AnswerOfTheDbPoolService>> _answer;
   readonly CancellationTokenSource _stopping = new();
   readonly Task _accepting;

   ///<summary>The answers being given, which only the accepting loop changes, and <see cref="DisposeAsync"/> reads once the loop has ended.</summary>
   readonly List<Task> _answering = [];

   ///<summary>Starts listening at <paramref name="listenAt"/>, and answering each request with what <paramref name="answer"/> gives. An IPv6<br/>
   /// address of every interface, <see cref="IPAddress.IPv6Any"/>, listens for IPv4 connections too, so that a machine's name that resolves<br/>
   /// to its IPv6 addresses first connects at once. Port 0 has the operating system pick a free one, which <see cref="Port"/> tells.</summary>
   internal DbPoolServiceListener(IPEndPoint listenAt, Func<DbPoolServiceRequest, Task<AnswerOfTheDbPoolService>> answer)
   {
      _answer = answer;
      _listener = new TcpListener(listenAt);
      if(listenAt.Address.Equals(IPAddress.IPv6Any)) _listener.Server.DualMode = true;
      _listener.Start();
      _accepting = Task.Run(AcceptUntilStoppedAsync);
   }

   ///<summary>The port it listens at.</summary>
   internal int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

   ///<summary>Completes when the listener has stopped accepting connections: once told to, or on a failure, which it then holds.</summary>
   internal Task Stopped => _accepting;

   ///<summary>Stops accepting connections. The requests taken already go on to be answered.</summary>
   internal async Task StopAcceptingAsync()
   {
      if(!_stopping.IsCancellationRequested) await _stopping.CancelAsync().caf();
      await _accepting.caf(ConfigureAwaitOptions.SuppressThrowing);
   }

   ///<summary>Stops accepting connections, waits for the answers being given, and stops listening.</summary>
   public async ValueTask DisposeAsync()
   {
      await StopAcceptingAsync().caf();
      await Task.WhenAll(_answering).caf();
      _listener.Dispose();
      _stopping.Dispose();
   }

   async Task AcceptUntilStoppedAsync()
   {
      try
      {
         while(true)
         {
            if(await TheNextConnectionAsync().caf() is not {} connection) continue;
            _answering.RemoveAll(it => it.IsCompleted);
            _answering.Add(AnswerTheRequestOverAsync(connection));
         }
      }
      catch(OperationCanceledException) when(_stopping.IsCancellationRequested) //The listener stops: the cancelled accept is how the loop is told.
      {
      }
      catch(SocketException aborted) when(_stopping.IsCancellationRequested && aborted.SocketErrorCode == SocketError.OperationAborted) //The listener stops, as above. On Windows, .NET fails an accept so when it is cancelled while it is being started.
      {
      }
   }

   ///<summary>The next connection a client makes, or null when the client reset it before the service accepted it: on Windows, accepting<br/>
   /// it then fails, for that connection alone. A client resets a connection that it gives up on, as when no answer came in time, or its<br/>
   /// reservation was cancelled, and one the service was too busy to accept meanwhile waits in the listening socket's queue.</summary>
   ///<remarks>Seen with a proxy in front of the service, which accepted nothing while a pool gave up on its request: the next accept failed<br/>
   /// with <see cref="SocketError.ConnectionReset"/> (10054). A loop that let it end would accept no more connections.</remarks>
   async Task<Socket?> TheNextConnectionAsync()
   {
      try
      {
         return await _listener.AcceptSocketAsync(_stopping.Token).caf();
      }
      catch(SocketException reset) when(reset.SocketErrorCode == SocketError.ConnectionReset)
      {
         ServiceLog.Warning(reset, "A client reset a connection to the DbPool service before the service accepted it.");
         return null;
      }
   }

   ///<summary>How long the service waits for a client to end a connection once it has written the answer, before it closes the connection<br/>
   /// itself.</summary>
   static readonly TimeSpan PatienceWithTheClientsEnd = TimeSpan.FromSeconds(5);

   ///<summary>Waits, for at most <see cref="PatienceWithTheClientsEnd"/>, for the client to end the connection, as a client does once it has<br/>
   /// read the answer: so that the connection ends by the client's abort, which leaves no trace of it on either machine.</summary>
   ///<remarks>A connection the service closed first would wait out its close for two minutes on Windows, one on Linux, keeping the client's
   /// port for that time: a connection for each request, at some 130 requests a second from one machine, would use up its ports for the
   /// service. A client of an earlier version, which closes in the usual way, ends the wait as well.</remarks>
   static async Task TheClientEndsTheConnectionAsync(NetworkStream connection)
   {
      using var patience = new CancellationTokenSource(PatienceWithTheClientsEnd);
      var anyMoreBytes = new byte[1];
      try
      {
         while(await connection.ReadAsync(anyMoreBytes, patience.Token).caf() != 0) {}
      }
      catch(Exception ended) when(ended is IOException or OperationCanceledException) //The client's abort resets the connection, which is how it ends it; or it kept the connection past the patience, and the service closes it.
      {
      }
   }

   ///<summary>Reads the request that comes over <paramref name="connection"/>, and writes the answer to it: a refusal saying why, when the<br/>
   /// request can't be read, such as one of another version of the protocol. Each read and write gives up after<br/>
   /// <see cref="DbPoolServiceWire.PatienceForAnAnswer"/>, which the client waits no longer for.</summary>
   async Task AnswerTheRequestOverAsync(Socket connection)
   {
      try
      {
         connection.NoDelay = true;
         var stream = new NetworkStream(connection, ownsSocket: true);
         await using var _ = stream.caf();
         var wire = new DbPoolServiceWire(stream);
         AnswerOfTheDbPoolService answer;
         try
         {
            using var patienceWithTheRequest = new CancellationTokenSource(DbPoolServiceWire.PatienceForAnAnswer);
            answer = await _answer(await wire.ReadRequestAsync(patienceWithTheRequest.Token).caf()).caf();
         }
         catch(UnreadableDbPoolServiceMessageException unreadable)
         {
            ServiceLog.Warning(unreadable, $"A request the DbPool service can't read came from {connection.RemoteEndPoint}: from an older DbPool client, which speaks another protocol, or another program.");
            answer = new UnreadableRequestRefused(unreadable.Message);
         }

         using var patienceWithTheAnswer = new CancellationTokenSource(DbPoolServiceWire.PatienceForAnAnswer);
         await wire.WriteAsync(answer, patienceWithTheAnswer.Token).caf();
         await TheClientEndsTheConnectionAsync(stream).caf();
      }
      catch(Exception ended) when(ended is IOException or OperationCanceledException) //The client went away, or kept silent, before its answer: a client makes its request again on a connection of its own.
      {
         ServiceLog.Warning(ended, "A connection to the DbPool service ended before its request was answered.");
      }
#pragma warning disable CA1031 // The guard around the answer to one request, which the others must outlive: the failure is logged, and the client, which got no answer, makes its request again.
      catch(Exception failed)
#pragma warning restore CA1031
      {
         ServiceLog.Error(failed, "Answering a request of a pool failed.");
      }
   }
}
