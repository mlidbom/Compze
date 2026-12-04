using Compze.DependencyInjection;
using Compze.Tessaging.Endpoints;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers._internal;
using Compze.Threading;
using Compze.Underscore;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>
/// The endpoint host tests use: an <see cref="EndpointHost"/> plus the per-tier test wiring that hands each registered
/// endpoint its test concerns at construction — the host's one tessages-in-flight tracker, the transport and serializers the test selected,
/// the declared domain database (exactly-once tier), and participation in the host's endpoint
/// registry: a real interprocess registry, the same announce/discover pipeline a production same-machine suite runs, private
/// to this host and deleted with it.
///
/// All endpoints are built from clones of one root container, so they share the root's pooled database reservations and serializer registrations. On
/// dispose the host waits until no tessages are in flight and rethrows any background exceptions no assertion observed, so
/// tests cannot silently drop in-flight work or background failures.
///</summary>
public class TestingEndpointHost : EndpointHost
{
   static readonly WaitTimeout EndpointsAtRestTimeout = WaitTimeout.Seconds(10);
   static readonly TimeSpan EndpointsMeetingTimeout = TimeSpan.FromSeconds(30);

   readonly TessagesInFlightTracker _tessagesInFlightTracker = new();
   readonly IDependencyInjectionContainer _rootContainer;
   readonly bool _ownsRootContainer;
   readonly DirectoryInfo _endpointRegistryDirectory;
   readonly InterprocessEndpointRegistry _endpointRegistry;

   TestingEndpointHost(IDependencyInjectionContainer rootContainer, bool ownsRootContainer,
                       Action<IComponentRegistrar> registerTransport,
                       Action<ExactlyOnceEndpointBuilder>? configureDomainDatabase) : base(rootContainer.CreateCloneContainerBuilder)
   {
      _rootContainer = rootContainer;
      _ownsRootContainer = ownsRootContainer;

      _endpointRegistryDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "TestingHostEndpointRegistries", Guid.NewGuid().ToString("N")))._mutate(it => it.Create());
      _endpointRegistry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(EnvironmentForTheStudy(), _endpointRegistryDirectory);
      string EnvironmentForTheStudy() => System.Environment.GetEnvironmentVariable("COMPZE_STOP_STUDY_ISOLATE") == "1"
                                             ? _endpointRegistryDirectory.Name
                                             : System.Environment.GetEnvironmentVariable("COMPZE_STOP_STUDY_ALIAS") ?? "EndpointRegistry";
      Environment = new TestingEndpointEnvironment(_tessagesInFlightTracker, _endpointRegistry, registerTransport, configureDomainDatabase);
   }

   ///<summary>Applies this host's transport and database choices to its endpoints. They share its tracker and private registry.</summary>
   class TestingEndpointEnvironment(TessagesInFlightTracker tessagesInFlightTracker, InterprocessEndpointRegistry endpointRegistry,
                                    Action<IComponentRegistrar> registerTransport, Action<ExactlyOnceEndpointBuilder>? configureDomainDatabase) : IEndpointEnvironment
   {
      readonly TessagesInFlightTracker _tessagesInFlightTracker = tessagesInFlightTracker;
      readonly InterprocessEndpointRegistry _endpointRegistry = endpointRegistry;
      readonly Action<IComponentRegistrar> _registerTransport = registerTransport;
      readonly Action<ExactlyOnceEndpointBuilder>? _configureDomainDatabase = configureDomainDatabase;

      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.TrackTessagesInFlightWith(_tessagesInFlightTracker);
         endpointBuilder.TransportProtocol(_registerTransport);
         endpointBuilder.ParticipateIn(_endpointRegistry);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder)
      {
         if(_configureDomainDatabase is null)
            throw new InvalidOperationException($"Hosting exactly-once endpoint {endpointBuilder.Configuration.Id} requires a database binding. Pass configureDomainDatabase to TestingEndpointHost.Create.");
         endpointBuilder.UseTestDirectoryForTommandRunnerLocks(new DirectoryInfo(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "TommandRunners")));
         _configureDomainDatabase(endpointBuilder);
      }
   }

   ///<summary>Builds and owns the root whose registrations its endpoints clone. Register the chosen serializers on
   /// <paramref name="rootBuilder"/>. Supply the transport registration for each endpoint and, when hosting an
   /// exactly-once endpoint, declare its database through <paramref name="configureDomainDatabase"/>.</summary>
   ///<remarks>Use <see cref="DatabaseByEndpointId"/> to reserve by endpoint id. Each id then keeps its own data across
   /// host restarts on the same live root. Disposing an owning host also releases the root's reservations.</remarks>
   public static TestingEndpointHost Create(IContainerBuilder rootBuilder, Action<IComponentRegistrar> registerTransport,
                                            Action<ExactlyOnceEndpointBuilder>? configureDomainDatabase = null)
   {
      //review-naming: Create, registerTransport and configureDomainDatabase for explicitly composed testing hosts.
      return new TestingEndpointHost(rootBuilder.Build(), ownsRootContainer: true, registerTransport, configureDomainDatabase);
   }

   ///<summary>Hosts endpoints on clones of a caller-owned root. Disposing this host leaves the root and its database
   /// reservations available to the next host. <see cref="DatabaseByEndpointId"/> binds each endpoint to the reservation
   /// keyed by its id, so rebuilding the same endpoint on that root reopens its database.</summary>
   public static TestingEndpointHost Create(IDependencyInjectionContainer rootContainer, Action<IComponentRegistrar> registerTransport,
                                            Action<ExactlyOnceEndpointBuilder>? configureDomainDatabase = null) =>
      new(rootContainer, ownsRootContainer: false, registerTransport, configureDomainDatabase);

   ///<summary>Uses each exactly-once endpoint's durable id as its connection-string name. Pass the selected provider's ordinary named domain
   /// database declaration as <paramref name="declareDomainDatabase"/> and its persistence registrations as <paramref name="registerSqlLayers"/>.</summary>
   ///<remarks>With a test pool on the root, the durable <see cref="EndpointId"/> is its reservation name. Hosts sharing that root therefore
   /// reopen the same database for the same endpoint after a restart, while distinct ids keep their databases separate.</remarks>
   public static Action<ExactlyOnceEndpointBuilder> DatabaseByEndpointId(
      Func<IComponentRegistrar, string, IComponentRegistrar> declareDomainDatabase, Func<IComponentRegistrar, IComponentRegistrar> registerSqlLayers)
   {
      //review-naming: DatabaseByEndpointId selects the connection-string name from the endpoint's durable id.
      return endpoint => endpoint.ConfigurePersistence(registrar =>
         registerSqlLayers(declareDomainDatabase(registrar, endpoint.Configuration.Id.ToString())));
   }

   ///<summary>Awaits every endpoint of this host remembering every other endpoint of the host as a peer — mutual first<br/>
   /// contact. <see cref="EndpointHost.StartAsync"/> completes when every endpoint has started; whether the endpoints have<br/>
   /// *discovered each other* is topology convergence, completing at signal latency after the start. A specification whose<br/>
   /// very next act rides that discovery — an exactly-once tevent whose fan-out membership is the remembered subscribers<br/>
   /// (first contact is the boundary: a tevent published before a subscriber was ever met is not owed to it), an assertion<br/>
   /// over peer memory, an ambiguity pin needing every advertising handler visible — awaits this after starting, instead of<br/>
   /// racing the reconciliation. A production composition awaits what it needs through the production surfaces instead:<br/>
   /// readiness for the types it will send to, <c>RequirePeers</c> for best-effort tevents, waiting sends for the rest.</summary>
   public async Task AwaitEndpointsHaveMetEachOtherAsync(CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var endpoints = Endpoints.OfType<Endpoint>().ToList();
      var deadline = DateTime.UtcNow + EndpointsMeetingTimeout;
      foreach(var endpoint in endpoints)
      {
         var peerRegistry = endpoint.ServiceLocator.Resolve<IPeerRegistry>();
         foreach(var other in endpoints.Where(other => !other.Id.Equals(endpoint.Id)))
         {
            while(!peerRegistry.Peers.Any(peer => peer.Id.Equals(other.Id)))
            {
               if(DateTime.UtcNow > deadline) throw new TimeoutException($"Endpoint '{endpoint.Id}' has not met endpoint '{other.Id}' within {EndpointsMeetingTimeout}.");
               await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken).caf();
            }
         }
      }
   }

   bool _disposed;
#pragma warning disable CA2213 // The late disposal after a timed-out attempt must still be able to enter this gate.
   readonly SemaphoreSlim _rootDisposalGate = new(1, 1);
#pragma warning restore CA2213

#pragma warning disable CA1031 // We want to catch all exceptions and throw an aggregate if there are multiple
   protected override async ValueTask DisposeAsync(bool disposing) => await DisposeAsync(disposing, waitForEndpointsToBeAtRest: true).caf();

   async ValueTask DisposeAsync(bool disposing, bool waitForEndpointsToBeAtRest)
   {
      await _rootDisposalGate.WaitAsync().caf();
      try { await DisposeHostAndRootAsync(disposing, waitForEndpointsToBeAtRest).caf(); }
      finally { _rootDisposalGate.Release(); }
   }

   async Task DisposeHostAndRootAsync(bool disposing, bool waitForEndpointsToBeAtRest)
   {
      if(_disposed) return;
      _disposed = true;

      List<Exception> unobservedExceptions = [];
      if(waitForEndpointsToBeAtRest && !DisposalDeferred && !Endpoints.OfType<Endpoint>().Any(endpoint => endpoint.WaitingAfterStopTimeout))
      {
         try
         {
            await _tessagesInFlightTracker.AwaitNoTessagesInFlightAsync(EndpointsAtRestTimeout).caf();
         }
         catch(Exception e)
         {
            unobservedExceptions.Add(e);
         }
      }

      try
      {
         await base.DisposeAsync(disposing).caf();
      }
      catch(AggregateException aggregateException)
      {
         unobservedExceptions.AddRange(aggregateException.Flatten().InnerExceptions);
      }
      catch(Exception e)
      {
         unobservedExceptions.Add(e);
      }

      if(DisposalDeferred)
      {
         _disposed = false;
         throw new AggregateException("Endpoint disposal is waiting for its stopping work to finish.", unobservedExceptions);
      }

      //After the endpoints have stopped: a stopping endpoint's inbox drains, and a try still running then may mark its tessage failed.
      unobservedExceptions.AddRange(_tessagesInFlightTracker.GetExceptions());

      if(_ownsRootContainer)
      {
         try
         {
            await _rootContainer.DisposeAsync().caf();
         }
         catch(Exception e)
         {
            unobservedExceptions.Add(e);
         }
      }

      try
      {
         //After the endpoints are disposed: their retracting phase writes to the registry.
         _endpointRegistry.Dispose();
         //bug: this delete failed once, in a full local run on Windows (2026-11-26, AccountManagement's
         //   Login_with_the_correct_email_and_password_succeeds): "The process cannot access the file 'EndpointRegistry.mmf' because it is being
         //   used by another process", just after the registry was disposed. Who held it is unknown: perhaps a virus scanner opening a file just
         //   written, which CommitJournal.RetriedWhileAnotherProgramHoldsTheFile tries again for. Try again the same way, and name who uses the
         //   file when giving up, as Windows tells it through NtQueryInformationFile's FileProcessIdsUsingFileInformation, so the next failure
         //   says who.
         _endpointRegistryDirectory.Delete(recursive: true);
      }
      catch(Exception e)
      {
         unobservedExceptions.Add(e);
      }

      if(unobservedExceptions.Any())
      {
         throw new AggregateException("Unhandled exceptions in testing endpoint host", unobservedExceptions);
      }
   }
#pragma warning restore CA1031

   ///<summary>Disposes without first waiting for the endpoints to come to rest — for tests that deliberately leave work in flight, such as queued tessages that must never be delivered.</summary>
   public async Task DisposeWithoutWaitingForEndpointsToBeAtRestAsync() => await DisposeAsync(true, waitForEndpointsToBeAtRest: false).caf();
}
