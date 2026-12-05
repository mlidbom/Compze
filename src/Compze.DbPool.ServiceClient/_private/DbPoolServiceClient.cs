using System.Diagnostics;
using System.Net.Sockets;
using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.ResourceAccess;

namespace Compze.DbPool.ServiceClient._private;

///<summary>This process's client of the DbPool service at one address: one for each such address, shared by every pool in the process, for<br/>
/// as long as the process lives. Each request goes over a connection of its own, which carries the request and the service's answer<br/>
/// (<see cref="DbPoolServiceWire"/>).</summary>
///<remarks>Until the process has had an answer from the service, a request tells at once that no service is there: when its machine's name<br/>
/// doesn't resolve, nothing listens at the address, nothing answers the connect within <see cref="PatienceWhileFindingTheService"/>, or<br/>
/// what answers is no DbPool service of this version. Once it has had one, an exchange that fails, as when the service restarts, is made<br/>
/// again until the service has been unreachable for <see cref="PatienceWithAnUnreachableService"/>: making a request twice has the effect<br/>
/// of making it once.</remarks>
///<remarks>The synchronous <see cref="Exchange{TAnswer}"/> needs no thread-pool thread, as a pool's reservations are synchronous, as<br/>
/// <see cref="Compze.DbPool.DbPool.ConnectionStringFor"/> is, and a test's first may be made while the other tests keep every thread-pool<br/>
/// thread busy: it connects with <see cref="BlockingConnect"/>, and reads and writes the blocking socket, whose own timeouts end a wait for<br/>
/// the service. A request is no part of a transaction of its caller's, such as the one a test's first reservation may run in: the<br/>
/// connection enlists in none.</remarks>
sealed class DbPoolServiceClient
{
   ///<summary>How long a request waits for the service to be reachable again, once the process has found it, before it gives up: long<br/>
   /// enough for the service to restart.</summary>
   static readonly TimeSpan PatienceWithAnUnreachableService = TimeSpan.FromSeconds(30);

   ///<summary>How long the process's first request may take to find the service: a service that doesn't run is told at once, whatever a<br/>
   /// reservation would wait for a database.</summary>
   static readonly TimeSpan PatienceWhileFindingTheService = TimeSpan.FromSeconds(5);

   static readonly TimeSpan PauseBeforeTryingAgain = TimeSpan.FromMilliseconds(200);

   static readonly IThreadShared<Dictionary<DbPoolServiceAddress, DbPoolServiceClient>> ClientsOfThisProcess = IThreadShared.New(new Dictionary<DbPoolServiceAddress, DbPoolServiceClient>());

   ///<summary>The client of the service <paramref name="service"/> names.</summary>
   internal static DbPoolServiceClient Of(ConfiguredDbPoolService service) => ClientsOfThisProcess.Locked(clients =>
   {
      if(!clients.TryGetValue(service.Address, out var client))
         clients[service.Address] = client = new DbPoolServiceClient(service);
      return client;
   });

   readonly DbPoolServiceAddress _service;

   ///<summary>Where the address comes from, for a message to name: see <see cref="ConfiguredDbPoolService.WhereItComesFrom"/>.</summary>
   readonly string _whereTheAddressComesFrom;

   readonly IThreadShared<WhatTheProcessKnowsOfTheService> _known = IThreadShared.New(new WhatTheProcessKnowsOfTheService());

   DbPoolServiceClient(ConfiguredDbPoolService service)
   {
      _service = service.Address;
      _whereTheAddressComesFrom = service.WhereItComesFrom;
   }

   ///<summary>Makes <paramref name="request"/> of the service and returns its answer, once the service didn't refuse: throws<br/>
   /// <see cref="DbPoolServiceRefusedException"/> when it did, <see cref="DbPoolServiceNotFoundException"/> when the process looked for the<br/>
   /// service for the first time and found none, and <see cref="DbPoolServiceUnreachableException"/> when the service it had found stayed<br/>
   /// unreachable too long.</summary>
   internal TAnswer Exchange<TAnswer>(DbPoolServiceRequest<TAnswer> request, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService
   {
      var attempts = new Attempts(this);
      while(true)
      {
         cancellationToken.ThrowIfCancellationRequested();
         try
         {
            return Answered(ExchangeOnce(request, attempts.Start(), cancellationToken));
         }
         catch(ExchangeFailedException failed) when(!cancellationToken.IsCancellationRequested)
         {
            attempts.Failed(failed);
            Thread.Sleep(PauseBeforeTryingAgain);
         }
      }
   }

   ///<summary><see cref="Exchange{TAnswer}"/>, for a caller that awaits it: no thread waits while the request crosses the network, nor while<br/>
   /// the service makes it wait.</summary>
   internal async Task<TAnswer> ExchangeAsync<TAnswer>(DbPoolServiceRequest<TAnswer> request, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService
   {
      var attempts = new Attempts(this);
      while(true)
      {
         cancellationToken.ThrowIfCancellationRequested();
         try
         {
            return Answered(await ExchangeOnceAsync(request, attempts.Start(), cancellationToken).caf());
         }
         catch(ExchangeFailedException failed) when(!cancellationToken.IsCancellationRequested)
         {
            attempts.Failed(failed);
            await Task.Delay(PauseBeforeTryingAgain, cancellationToken).caf();
         }
      }
   }

   TAnswer Answered<TAnswer>(TAnswer answer) where TAnswer : AnswerOfTheDbPoolService
   {
      _known.Locked(it => it.ServiceWasFound = true);
      answer.AssertNotRefused();
      return answer;
   }

   TAnswer ExchangeOnce<TAnswer>(DbPoolServiceRequest<TAnswer> request, TimeSpan patienceForTheConnect, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService
   {
      using var connection = new NetworkStream(Connected(patienceForTheConnect, cancellationToken), ownsSocket: true);
      using var cancellation = cancellationToken.Register(connection.Dispose); //Ends a blocking read or write, which no cancellation token reaches.
      try
      {
         var wire = new DbPoolServiceWire(connection);
         wire.Write(request);
         return wire.ReadAnswer<TAnswer>();
      }
      catch(Exception exchangeEnded) when(exchangeEnded is IOException or ObjectDisposedException)
      {
         cancellationToken.ThrowIfCancellationRequested();
         throw TheAnswerWasLost(exchangeEnded);
      }
      catch(UnreadableDbPoolServiceMessageException unreadable)
      {
         throw TheAnswerWasUnreadable(unreadable);
      }
   }

   async Task<TAnswer> ExchangeOnceAsync<TAnswer>(DbPoolServiceRequest<TAnswer> request, TimeSpan patienceForTheConnect, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService
   {
      //The connect is a blocking one: it waits on a thread of its own, so that the caller's thread is free meanwhile.
      var socket = await TaskCE.RunOnDedicatedThreadAsync(() => Connected(patienceForTheConnect, cancellationToken)).caf();
      var connection = new NetworkStream(socket, ownsSocket: true);
      await using var _ = connection.caf();
      using var patienceForTheAnswer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
      patienceForTheAnswer.CancelAfter(DbPoolServiceWire.PatienceForAnAnswer);
      try
      {
         var wire = new DbPoolServiceWire(connection);
         await wire.WriteAsync(request, patienceForTheAnswer.Token).caf();
         return await wire.ReadAnswerAsync<TAnswer>(patienceForTheAnswer.Token).caf();
      }
      catch(OperationCanceledException timedOut)
      {
         cancellationToken.ThrowIfCancellationRequested();
         throw TheAnswerWasLost(timedOut);
      }
      catch(IOException exchangeEnded)
      {
         cancellationToken.ThrowIfCancellationRequested();
         throw TheAnswerWasLost(exchangeEnded);
      }
      catch(UnreadableDbPoolServiceMessageException unreadable)
      {
         throw TheAnswerWasUnreadable(unreadable);
      }
   }

   ///<summary>A blocking socket connected to the service, whose reads and writes give up after <see cref="DbPoolServiceWire.PatienceForAnAnswer"/>:<br/>
   /// the operating system's own timeouts, which need no thread-pool thread to fire.</summary>
   Socket Connected(TimeSpan patience, CancellationToken cancellationToken)
   {
      Socket socket;
      try
      {
         socket = BlockingConnect.To(_service.EndPoint, patience, cancellationToken);
      }
      catch(SocketException failed) when(failed.SocketErrorCode is SocketError.HostNotFound or SocketError.NoData)
      {
         throw TheConnectFailed($"the name of the machine at {ServiceAddress}, {_whereTheAddressComesFrom}, doesn't resolve.", failed);
      }
      catch(SocketException failed) when(failed.SocketErrorCode == SocketError.ConnectionRefused)
      {
         throw TheConnectFailed($"nothing listens at {ServiceAddress}, {_whereTheAddressComesFrom}.", failed);
      }
      catch(SocketException failed)
      {
         throw TheConnectFailed($"connecting to {ServiceAddress}, {_whereTheAddressComesFrom}, failed: {failed.Message}", failed);
      }
      catch(TimeoutException timedOut)
      {
         throw TheConnectFailed($"nothing answered a connect to {ServiceAddress}, {_whereTheAddressComesFrom}, within {patience.TotalSeconds:0.#} seconds: the machine is off or out of reach, or a firewall drops the connection.", timedOut);
      }

      socket.NoDelay = true;
      socket.ReceiveTimeout = socket.SendTimeout = (int)DbPoolServiceWire.PatienceForAnAnswer.TotalMilliseconds;
      return socket;
   }

   static ExchangeFailedException TheConnectFailed(string why, Exception cause) => new(ExchangeFailedException.Failure.TheConnect, why, cause);

   ExchangeFailedException TheAnswerWasLost(Exception cause) =>
      new(ExchangeFailedException.Failure.TheAnswerWasLost,
          IsATimeout(cause)
             ? $"the DbPool service at {ServiceAddress}, {_whereTheAddressComesFrom}, gave no answer within {DbPoolServiceWire.PatienceForAnAnswer.TotalSeconds} seconds."
             : $"the connection to {ServiceAddress}, {_whereTheAddressComesFrom}, ended before an answer came: {cause.Message}",
          cause);

   static bool IsATimeout(Exception cause) => cause is OperationCanceledException || cause.InnerException is SocketException { SocketErrorCode: SocketError.TimedOut };

   ExchangeFailedException TheAnswerWasUnreadable(UnreadableDbPoolServiceMessageException unreadable) =>
      new(ExchangeFailedException.Failure.TheAnswerWasUnreadable, $"what answers at {ServiceAddress}, {_whereTheAddressComesFrom}, answered as no DbPool service of this version: {unreadable.Message}", unreadable);

   ///<summary>The address of the service as <see cref="DbPoolServiceAddress.Parse"/> reads it, such as <c>192.168.0.11:7531</c>, for a message to<br/>
   /// name.</summary>
   string ServiceAddress => _service.ToString();

   ///<summary>How to start a DbPool service: first the one installed on this machine, when the service's address is of this machine and a<br/>
   /// service is installed here (<see cref="InstalledDbPoolService"/>).</summary>
   string HowToStartAService => _service.IsOfThisMachine && InstalledDbPoolService.HowToStartTheOneOnThisMachine() is {} howToStartTheInstalledOne
                                   ? $"{howToStartTheInstalledOne} {HowToStartAnyService}"
                                   : HowToStartAnyService;

   static string HowToStartAnyService => $"The PostgreSQL, MySQL and SQL Server pools reserve their databases from a DbPool service: start one on this machine, as the .NET tool Compze.DbPool.Service does with 'compze-dbpool-service run', or name the machine and port of one, such as '192.168.0.11:7531', in the test project's build property {DbPoolServiceProjectSetting.Name}.";

   ///<summary>What the process knows of the service: whether it has had an answer from it, after which a request waits for a service that<br/>
   /// restarts.</summary>
   sealed class WhatTheProcessKnowsOfTheService
   {
      internal bool ServiceWasFound { get; set; }
   }

   ///<summary>The attempts of one request, and how long they may go on: until the process has found the service, for<br/>
   /// <see cref="PatienceWhileFindingTheService"/> from the request's start; once it has, until the service has been unreachable for<br/>
   /// <see cref="PatienceWithAnUnreachableService"/>, from the start of the first attempt that failed.</summary>
   sealed class Attempts
   {
      readonly DbPoolServiceClient _client;
      readonly bool _isASearchForTheService;
      readonly long _requestStartedAt = Stopwatch.GetTimestamp();
      long _attemptStartedAt;
      long? _unreachableSince;

      ///<summary>The failure that made the service unreachable, once the process had found it: what a message says of why, rather than how the<br/>
      /// last attempt failed, whose connect may have had only what was left of the patience.</summary>
      ExchangeFailedException? _firstFailure;

      internal Attempts(DbPoolServiceClient client)
      {
         _client = client;
         _isASearchForTheService = !client._known.Locked(it => it.ServiceWasFound);
      }

      ///<summary>Starts an attempt: returns how long its connect may wait for the service to answer, what is left of the request's patience.</summary>
      internal TimeSpan Start()
      {
         _attemptStartedAt = Stopwatch.GetTimestamp();
         return _isASearchForTheService ? Left(PatienceWhileFindingTheService, _requestStartedAt)
                : _unreachableSince is {} since ? Left(PatienceWithAnUnreachableService, since)
                : PatienceWithAnUnreachableService;
      }

      static TimeSpan Left(TimeSpan patience, long since) => patience - Stopwatch.GetElapsedTime(since);

      ///<summary>Notes that the attempt failed with <paramref name="failed"/>: throws <see cref="DbPoolServiceNotFoundException"/> or<br/>
      /// <see cref="DbPoolServiceUnreachableException"/> when no attempt may follow it.</summary>
      internal void Failed(ExchangeFailedException failed)
      {
         if(_isASearchForTheService)
         {
            if(failed.ShowsThatNoServiceIsThere || Left(PatienceWhileFindingTheService, _requestStartedAt) <= PauseBeforeTryingAgain)
               throw new DbPoolServiceNotFoundException($"No DbPool service was found: {failed.Message}{WhatAnswersThere(failed)} {_client.HowToStartAService}", failed);
         } else
         {
            var unreachableSince = _unreachableSince ??= _attemptStartedAt;
            var firstFailure = _firstFailure ??= failed;
            if(Left(PatienceWithAnUnreachableService, unreachableSince) <= PauseBeforeTryingAgain)
               throw new DbPoolServiceUnreachableException($"The DbPool service at {_client.ServiceAddress}, {_client._whereTheAddressComesFrom}, has been unreachable for {Stopwatch.GetElapsedTime(unreachableSince).TotalSeconds:0} seconds: {firstFailure.Message} {_client.HowToStartAService}", failed);
         }

         _client.Log().Warning(failed, $"An exchange with the DbPool service failed: {failed.Message} Trying again.");
      }

      static string WhatAnswersThere(ExchangeFailedException failed) =>
         failed.WhatFailed == ExchangeFailedException.Failure.TheConnect
            ? ""
            : " Something else may listen there: an older DbPool service, which speaks another protocol, or another program.";
   }

   ///<summary>One exchange with the service failed: <see cref="Exception.Message"/> says how, as a sentence that follows a message's start.</summary>
   sealed class ExchangeFailedException : Exception
   {
      internal enum Failure
      {
         ///<summary>The connect failed: the name doesn't resolve, nothing listens, or nothing answered.</summary>
         TheConnect,

         ///<summary>The connection ended before the whole answer came, or no answer came in time.</summary>
         TheAnswerWasLost,

         ///<summary>What answered is no answer of this version of the protocol.</summary>
         TheAnswerWasUnreadable
      }

      internal ExchangeFailedException(Failure whatFailed, string message, Exception cause) : base(message, cause) => WhatFailed = whatFailed;

      internal Failure WhatFailed { get; }

      ///<summary>Whether the failure shows that no DbPool service is at the address, rather than that an answer was lost on the way.</summary>
      internal bool ShowsThatNoServiceIsThere => WhatFailed != Failure.TheAnswerWasLost;
   }
}
