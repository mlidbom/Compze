using System.Net;
using System.Net.Sockets;
using System.Transactions;
using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.DependencyInjection.Microsoft;
using Compze.Hosting.AcrossMachines;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging._internal.Transport.Tcp;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Transport.Tcp;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.DbPool.ServiceClient._private;

///<summary>This process's connection to the DbPool service whose registry server listens at one address: one for each such address, shared<br/>
/// by every pool in the process, for as long as the process lives. It finds the service's endpoint in the service's registry, and finds it<br/>
/// again when the service has restarted and listens elsewhere.</summary>
sealed class DbPoolServiceConnection
{
   ///<summary>How long a tommand waits for the service to be reachable again, once the process has found it, before it gives up: long enough<br/>
   /// for the service to restart.</summary>
   static readonly TimeSpan PatienceWithAnUnreachableService = TimeSpan.FromSeconds(30);

   ///<summary>How long the process's first search for the service may take: connecting to its registry server, and seeing its endpoint<br/>
   /// announced there. A service that doesn't run is told at once, whatever a reservation would wait for a database.</summary>
   static readonly TimeSpan PatienceWhileFindingTheService = TimeSpan.FromSeconds(5);

   static readonly TimeSpan PauseBeforeTryingAgain = TimeSpan.FromMilliseconds(200);

   static readonly IThreadShared<Dictionary<string, DbPoolServiceConnection>> ConnectionsOfThisProcess = IThreadShared.New(new Dictionary<string, DbPoolServiceConnection>());

   ///<summary>The connection to the service whose registry server listens at <paramref name="registryServerListensAt"/>.</summary>
   internal static DbPoolServiceConnection To(EndPoint registryServerListensAt) => ConnectionsOfThisProcess.Locked(connections =>
   {
      var key = registryServerListensAt.ToString()!;
      if(!connections.TryGetValue(key, out var connection))
         connections[key] = connection = new DbPoolServiceConnection(registryServerListensAt);
      return connection;
   });

   readonly EndPoint _registryServerListensAt;
   readonly NetworkEndpointRegistry _registry;
   readonly TypermediaClient _client;

   readonly IThreadShared<ConnectedEndpoint> _connectedEndpoint = IThreadShared.New(new ConnectedEndpoint());

   DbPoolServiceConnection(EndPoint registryServerListensAt)
   {
      _registryServerListensAt = registryServerListensAt;
      _registry = NetworkEndpointRegistry.OpenOnServerAt(DbPoolServiceRegistry.Name, registryServerListensAt);
      _client = TypermediaClient.Build(new MicrosoftContainerBuilder(),
                                       builder =>
                                       {
                                          builder.ConfigureTransport(registrar => registrar.TcpEndpointTransportClient())
                                                 .DeclareRequiredTypeMappings(registrar => registrar.RequireMappedTypesFromAssemblyContaining<OpenPool>());
                                          builder.SystemTextJsonSerializer();
                                       });
   }

   ///<summary>Posts <paramref name="tommand"/> to the service and returns its answer, once the service didn't refuse. When the exchange<br/>
   /// fails, as when the service restarts, it finds the service again and posts the same tommand again, which each tommand to the service<br/>
   /// allows: posting one twice has the effect of posting it once. It gives up when the service stays unreachable for<br/>
   /// <see cref="PatienceWithAnUnreachableService"/>.</summary>
   ///<remarks>A pool's reservations and its return are no part of a transaction of its caller's, such as the one a test's first<br/>
   /// <see cref="Compze.DbPool.DbPool.ConnectionStringFor"/> may run in: the tommand is posted with the ambient transaction suppressed, as Tessaging<br/>
   /// posts no tommand to another endpoint within one.</remarks>
   internal TAnswer Post<TAnswer>(IAtMostOnceTypermediaTommand<TAnswer> tommand, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService =>
      TransactionScopeCe.Execute(() => PostUntilAnswered(tommand, cancellationToken), TransactionScopeOption.Suppress);

   ///<summary><see cref="Post{TAnswer}"/>, for a caller that awaits it: no thread waits while the tommand crosses the network.</summary>
   internal async Task<TAnswer> PostAsync<TAnswer>(IAtMostOnceTypermediaTommand<TAnswer> tommand, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService =>
      await TransactionScopeCe.SuppressAmbientAsync(() => PostUntilAnsweredAsync(tommand, cancellationToken)).caf();

   TAnswer PostUntilAnswered<TAnswer>(IAtMostOnceTypermediaTommand<TAnswer> tommand, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService
   {
      var failedExchanges = new FailedExchanges(this);
      while(true)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var endpoint = TheServicesEndpoint(cancellationToken);
         try
         {
            var answer = _client.Navigator.Post(tommand, cancellationToken);
            answer.AssertNotRefused();
            return answer;
         }
         catch(Exception exchangeFailed) when(IsALostExchange(exchangeFailed) && !cancellationToken.IsCancellationRequested)
         {
            failedExchanges.Note(endpoint, exchangeFailed);
            Thread.Sleep(PauseBeforeTryingAgain);
         }
      }
   }

   async Task<TAnswer> PostUntilAnsweredAsync<TAnswer>(IAtMostOnceTypermediaTommand<TAnswer> tommand, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService
   {
      var failedExchanges = new FailedExchanges(this);
      while(true)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var endpoint = await TheServicesEndpointAsync(cancellationToken).caf();
         try
         {
            var answer = await _client.Navigator.PostAsync(tommand, cancellationToken).caf();
            answer.AssertNotRefused();
            return answer;
         }
         catch(Exception exchangeFailed) when(IsALostExchange(exchangeFailed) && !cancellationToken.IsCancellationRequested)
         {
            failedExchanges.Note(endpoint, exchangeFailed);
            await Task.Delay(PauseBeforeTryingAgain, cancellationToken).caf();
         }
      }
   }

   ///<summary>Whether <paramref name="exchangeFailed"/> says that the tommand may not have reached the service, or its answer didn't come back:<br/>
   /// the service may have restarted, and the tommand is posted again.</summary>
   static bool IsALostExchange(Exception exchangeFailed) => exchangeFailed is TessageNotExecutedException or TessageOutcomeUnknownException;

   ///<summary>The address of the service's endpoint, connected to: the one the client is connected to, or, when it is connected to none, the<br/>
   /// one the service's registry lists, once it lists one.</summary>
   EndpointAddress TheServicesEndpoint(CancellationToken cancellationToken)
   {
      if(_connectedEndpoint.Locked(it => it.Address) is {} connectedTo) return connectedTo;
      var endpoint = TheServicesEndpointFoundThroughItsRegistry(cancellationToken);
      _client.Connect(endpoint, cancellationToken);
      _connectedEndpoint.Locked(it => it.ConnectedTo(endpoint));
      return endpoint;
   }

   async Task<EndpointAddress> TheServicesEndpointAsync(CancellationToken cancellationToken)
   {
      if(_connectedEndpoint.Locked(it => it.Address) is {} connectedTo) return connectedTo;
      //Finding the service is synchronous, a blocking connect and the registry's wait for its membership to change: it waits on a thread of
      //its own, as Tessaging's router waits on the registry.
      var endpoint = await TaskCE.RunOnDedicatedThreadAsync(() => TheServicesEndpointFoundThroughItsRegistry(cancellationToken)).caf();
      await _client.ConnectAsync(endpoint, cancellationToken).caf();
      _connectedEndpoint.Locked(it => it.ConnectedTo(endpoint));
      return endpoint;
   }

   ///<summary>The address of the service's endpoint, once the service's registry lists it. The first search a connection makes asserts that<br/>
   /// the registry server answers first (<see cref="AssertTheRegistryServerAnswers"/>). Needs no thread-pool thread, as a pool's<br/>
   /// reservations are synchronous, as <see cref="Compze.DbPool.DbPool.ConnectionStringFor"/> is.</summary>
   EndpointAddress TheServicesEndpointFoundThroughItsRegistry(CancellationToken cancellationToken)
   {
      var search = new Search(_connectedEndpoint.Locked(it => it.ServiceWasFound));
      if(search.IsTheFirst) AssertTheRegistryServerAnswers(search, cancellationToken);
      return TheServicesEndpointOnceTheRegistryListsIt(search, cancellationToken);
   }

   ///<summary>Connects to the service's registry server, and lets go at once: the registry tells nothing of a server it can't connect to but<br/>
   /// that it lists no endpoints, so this tells a missing service at once. Throws <see cref="DbPoolServiceNotFoundException"/> when the<br/>
   /// server's name doesn't resolve, nothing listens at its address, or nothing answers before <paramref name="search"/> ends.</summary>
   ///<remarks>The connect is a blocking one, which needs no thread-pool thread (<see cref="TcpConnection.Connect"/>).</remarks>
   void AssertTheRegistryServerAnswers(Search search, CancellationToken cancellationToken)
   {
      using var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
      try
      {
         TcpConnection.Connect(socket, _registryServerListensAt, search.TimeLeft, cancellationToken);
      }
      catch(SocketException failed) when(failed.SocketErrorCode is SocketError.HostNotFound or SocketError.NoData)
      {
         throw new DbPoolServiceNotFoundException($"No DbPool service was found: the name of the machine at {RegistryServerAddress}, {WhereTheAddressComesFrom}, doesn't resolve. {HowToStartAService}", failed);
      }
      catch(SocketException failed) when(failed.SocketErrorCode == SocketError.ConnectionRefused)
      {
         throw new DbPoolServiceNotFoundException($"No DbPool service was found: nothing listens at {RegistryServerAddress}, {WhereTheAddressComesFrom}. {HowToStartAService}", failed);
      }
      catch(SocketException failed)
      {
         throw new DbPoolServiceNotFoundException($"No DbPool service was found: connecting to {RegistryServerAddress}, {WhereTheAddressComesFrom}, failed: {failed.Message} {HowToStartAService}", failed);
      }
      catch(TimeoutException timedOut)
      {
         throw new DbPoolServiceNotFoundException($"No DbPool service was found: nothing answered at {RegistryServerAddress}, {WhereTheAddressComesFrom}, within {PatienceWhileFindingTheService.TotalSeconds} seconds: the machine is off or out of reach, or a firewall drops the connection. {HowToStartAService}", timedOut);
      }
   }

   EndpointAddress TheServicesEndpointOnceTheRegistryListsIt(Search search, CancellationToken cancellationToken)
   {
      while(true)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var listed = _registry.ServerEndpointAddresses.ToList();
         if(listed.Count == 1) return listed[0];
         var timeLeft = search.TimeLeft;
         if(timeLeft <= TimeSpan.Zero)
         {
            if(listed.Count > 1)
               throw new DbPoolServiceUnreachableException($"The registry server at {RegistryServerAddress} lists {listed.Count} endpoints in the registry '{DbPoolServiceRegistry.Name}', where only a DbPool service's endpoint should be: {string.Join(", ", listed)}.");
            if(search.IsTheFirst)
               throw new DbPoolServiceNotFoundException($"No DbPool service was found: a registry server answers at {RegistryServerAddress}, {WhereTheAddressComesFrom}, but no DbPool service announced itself there within {PatienceWhileFindingTheService.TotalSeconds} seconds. The service there may have failed to start, or the server is another program's. {HowToStartAService}");
            throw new DbPoolServiceUnreachableException($"The DbPool service found through the registry server at {RegistryServerAddress} has been gone from it for {PatienceWithAnUnreachableService.TotalSeconds} seconds: the server is unreachable, or the service's endpoint isn't announced there. {HowToStartAService}");
         }

         _registry.AwaitPossibleMembershipChange(timeLeft, cancellationToken);
      }
   }

   ///<summary>The address of the registry server as it is written in <see cref="DbPoolServiceRegistry.AddressVariable"/>, such as<br/>
   /// <c>threadripper:7531</c>, for a message to name.</summary>
   string RegistryServerAddress => _registryServerListensAt is DnsEndPoint byName ? $"{byName.Host}:{byName.Port}" : _registryServerListensAt.ToString()!;

   static string WhereTheAddressComesFrom => Environment.GetEnvironmentVariable(DbPoolServiceRegistry.AddressVariable) is { Length: > 0 }
                                                ? $"which {DbPoolServiceRegistry.AddressVariable} names"
                                                : $"this machine's default, as {DbPoolServiceRegistry.AddressVariable} isn't set";

   ///<summary>How to start a DbPool service: first the one installed on this machine, when the registry server is on this machine and a<br/>
   /// service is installed here (<see cref="InstalledDbPoolService"/>).</summary>
   string HowToStartAService => TheRegistryServerIsOnThisMachine && InstalledDbPoolService.HowToStartTheOneOnThisMachine() is {} howToStartTheInstalledOne
                                   ? $"{howToStartTheInstalledOne} {HowToStartAnyService}"
                                   : HowToStartAnyService;

   static string HowToStartAnyService => $"The PostgreSQL, MySQL and SQL Server pools reserve their databases from a DbPool service: start one on this machine, as the .NET tool Compze.DbPool.Service does with 'compze-dbpool-service run', or point {DbPoolServiceRegistry.AddressVariable} at the machine and port of one, such as 'threadripper:7531'.";

   bool TheRegistryServerIsOnThisMachine => _registryServerListensAt switch
   {
      IPEndPoint address => IPAddress.IsLoopback(address.Address),
      DnsEndPoint address => address.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || address.Host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase),
      _ => false
   };

   ///<summary>A search for the service's endpoint in its registry. The first a connection makes ends within<br/>
   /// <see cref="PatienceWhileFindingTheService"/>, so that a service that doesn't run is told at once. One after the connection lost the<br/>
   /// service it had found waits <see cref="PatienceWithAnUnreachableService"/> for it, as when it restarts.</summary>
   sealed class Search
   {
      readonly DateTime _deadline;

      internal Search(bool serviceWasFoundBefore)
      {
         IsTheFirst = !serviceWasFoundBefore;
         _deadline = DateTime.UtcNow + (IsTheFirst ? PatienceWhileFindingTheService : PatienceWithAnUnreachableService);
      }

      internal bool IsTheFirst { get; }

      internal TimeSpan TimeLeft => _deadline - DateTime.UtcNow is var left && left > TimeSpan.Zero ? left : TimeSpan.Zero;
   }

   ///<summary>The exchanges of one post with the service that failed: the first starts the post's patience with an unreachable service.<br/>
   /// Each makes the connection find the service again, until the patience runs out.</summary>
   sealed class FailedExchanges
   {
      readonly DbPoolServiceConnection _connection;
      DateTime? _unreachableSince;

      internal FailedExchanges(DbPoolServiceConnection connection) => _connection = connection;

      ///<summary>Notes that the exchange with <paramref name="endpoint"/> failed with <paramref name="exchangeFailed"/>, and has the connection<br/>
      /// find the service again: throws <see cref="DbPoolServiceUnreachableException"/> once the service has been unreachable too long.</summary>
      internal void Note(EndpointAddress endpoint, Exception exchangeFailed)
      {
         _unreachableSince ??= DateTime.UtcNow;
         if(DateTime.UtcNow - _unreachableSince > PatienceWithAnUnreachableService)
            throw new DbPoolServiceUnreachableException($"The DbPool service at {endpoint}, found through its registry server at {_connection.RegistryServerAddress}, did not answer for {PatienceWithAnUnreachableService.TotalSeconds} seconds.", exchangeFailed);
         _connection.Log().Warning(exchangeFailed, $"An exchange with the DbPool service at {endpoint} failed. Finding the service again.");
         _connection._connectedEndpoint.Locked(it => it.ExchangeFailedWith(endpoint));
      }
   }

   ///<summary>The address of the service's endpoint the client is connected to: null until it connects, and after an exchange with the<br/>
   /// endpoint there failed, so that the next tommand finds it again.</summary>
   sealed class ConnectedEndpoint
   {
      internal EndpointAddress? Address { get; private set; }

      ///<summary>Whether the client has connected to the service before: a later search for it then waits for a service that restarts.</summary>
      internal bool ServiceWasFound { get; private set; }

      internal void ConnectedTo(EndpointAddress endpoint)
      {
         Address = endpoint;
         ServiceWasFound = true;
      }

      ///<summary>Forgets <paramref name="endpoint"/>, unless another call has connected to another endpoint since.</summary>
      internal void ExchangeFailedWith(EndpointAddress endpoint)
      {
         if(Address == endpoint) Address = null;
      }
   }
}
