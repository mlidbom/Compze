using System.Net;
using System.Transactions;
using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.DependencyInjection.Microsoft;
using Compze.Hosting.AcrossMachines;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Serialization.SystemTextJson.Wiring;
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
   ///<summary>How long a tommand waits for the service to be reachable before it gives up: long enough for the service to restart.</summary>
   static readonly TimeSpan PatienceWithAnUnreachableService = TimeSpan.FromSeconds(30);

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

   TAnswer PostUntilAnswered<TAnswer>(IAtMostOnceTypermediaTommand<TAnswer> tommand, CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService
   {
      var unreachableSince = (DateTime?)null;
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
         catch(Exception exchangeFailed) when(exchangeFailed is TessageNotExecutedException or TessageOutcomeUnknownException && !cancellationToken.IsCancellationRequested)
         {
            unreachableSince ??= DateTime.UtcNow;
            if(DateTime.UtcNow - unreachableSince > PatienceWithAnUnreachableService)
               throw new DbPoolServiceUnreachableException($"The DbPool service at {endpoint}, found through its registry server at {_registryServerListensAt}, did not answer for {PatienceWithAnUnreachableService.TotalSeconds} seconds.", exchangeFailed);
            this.Log().Warning(exchangeFailed, $"An exchange with the DbPool service at {endpoint} failed. Finding the service again.");
            _connectedEndpoint.Locked(it => it.ExchangeFailedWith(endpoint));
            Thread.Sleep(PauseBeforeTryingAgain);
         }
      }
   }

   ///<summary>The address of the service's endpoint, connected to: the one the client is connected to, or, when it is connected to none, the<br/>
   /// one the service's registry lists, once it lists one.</summary>
   EndpointAddress TheServicesEndpoint(CancellationToken cancellationToken)
   {
      if(_connectedEndpoint.Locked(it => it.Address) is {} connectedTo) return connectedTo;
      var endpoint = TheServicesEndpointOnceTheRegistryListsIt(cancellationToken);
      //review: a synchronous wait on the asynchronous connect: a pool's reservations are synchronous, as DbPool.ConnectionStringFor is. It
      //   waits once for each process, and once more each time the service has restarted.
      _client.ConnectAsync(endpoint).WaitUnwrappingException();
      _connectedEndpoint.Locked(it => it.Address = endpoint);
      return endpoint;
   }

   EndpointAddress TheServicesEndpointOnceTheRegistryListsIt(CancellationToken cancellationToken)
   {
      var deadline = DateTime.UtcNow + PatienceWithAnUnreachableService;
      while(true)
      {
         cancellationToken.ThrowIfCancellationRequested();
         var listed = _registry.ServerEndpointAddresses.ToList();
         if(listed.Count == 1) return listed[0];
         var timeLeft = deadline - DateTime.UtcNow;
         if(timeLeft <= TimeSpan.Zero)
            throw new DbPoolServiceUnreachableException(listed.Count == 0
                                                           ? $"No DbPool service was found through the registry server at {_registryServerListensAt} within {PatienceWithAnUnreachableService.TotalSeconds} seconds: the server is unreachable, or the service's endpoint isn't announced there."
                                                           : $"The registry server at {_registryServerListensAt} lists {listed.Count} endpoints in the registry '{DbPoolServiceRegistry.Name}', where only a DbPool service's endpoint should be: {string.Join(", ", listed)}.");
         _registry.AwaitPossibleMembershipChange(timeLeft, cancellationToken);
      }
   }

   ///<summary>The address of the service's endpoint the client is connected to: null until it connects, and after an exchange with the<br/>
   /// endpoint there failed, so that the next tommand finds it again.</summary>
   sealed class ConnectedEndpoint
   {
      internal EndpointAddress? Address { get; set; }

      ///<summary>Forgets <paramref name="endpoint"/>, unless another call has connected to another endpoint since.</summary>
      internal void ExchangeFailedWith(EndpointAddress endpoint)
      {
         if(Address == endpoint) Address = null;
      }
   }
}
