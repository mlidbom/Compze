using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.Tessaging.Endpoints;
using Compze.Hosting;
using Compze.Hosting.SameMachine;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging.Hosting.Testing._private;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>
/// The endpoint host tests use: an <see cref="EndpointHost"/> plus the per-tier test wiring that hands each registered
/// endpoint its test concerns at construction — the host's one tessages-in-flight tracker, the transport and serializers the test selected,
/// the declared domain database (exactly-once tier), the folder of the tommand runner locks of tests, and participation in the host's endpoint
/// registry: a real interprocess registry, the same announce/discover pipeline a production same-machine suite runs, private
/// to this host and deleted with it. An endpoint that should discover as its production composition has it discover runs in
/// <see cref="EnvironmentWithoutItsEndpointRegistry"/>, decorated with that discovery, instead.
///
/// All endpoints are built from clones of one root container, so they share the root's pooled database reservations and serializer registrations. On
/// dispose the host waits until no tessages are in flight and rethrows any background exceptions no assertion observed, so
/// tests cannot silently drop in-flight work or background failures. A test that means a tessage's handling to fail awaits
/// that failure with <see cref="AwaitHandlingFailureOfAsync{TTessage}"/>, and the host doesn't rethrow it. The same goes for an
/// endpoint that stops on a fatal failure of its own: the host throws that failure as it is disposed, unless the test awaited the
/// stop with <see cref="AwaitFatalStopOfAsync"/>.
///</summary>
public class TestingEndpointHost : EndpointHost
{
   static readonly WaitTimeout EndpointsAtRestTimeout = WaitTimeout.Seconds(10);
   static readonly TimeSpan EndpointsMeetingTimeout = TimeSpan.FromSeconds(30);
   static readonly TimeSpan HandlingFailureTimeout = TimeSpan.FromSeconds(30);
   static readonly TimeSpan FatalStopTimeout = TimeSpan.FromSeconds(30);

   readonly TessagesInFlightTracker _tessagesInFlightTracker = new();
   readonly IThreadShared<HashSet<Endpoint>> _endpointsWhoseFatalStopsWereAwaited = IThreadShared.New(new HashSet<Endpoint>());
   readonly IDependencyInjectionContainer _rootContainer;
   readonly bool _ownsRootContainer;
   readonly DirectoryInfo _endpointRegistryDirectory;
   readonly InterprocessEndpointRegistry _endpointRegistry;
   readonly EnvironmentWithoutTheTestingHostsEndpointRegistry _environmentWithoutItsEndpointRegistry;
   readonly EnvironmentInTheTestingHostsEndpointRegistry _environmentInItsEndpointRegistry;

   TestingEndpointHost(IDependencyInjectionContainer rootContainer, bool ownsRootContainer,
                       Action<IComponentRegistrar> registerTransport,
                       Action<ExactlyOnceEndpointBuilder>? configureDomainDatabase) : base(rootContainer.CreateCloneContainerBuilder)
   {
      _rootContainer = rootContainer;
      _ownsRootContainer = ownsRootContainer;

      _endpointRegistryDirectory = TestProcessDirectory.Subdirectory("TestingHostEndpointRegistries").CreateSubdirectory(Guid.NewGuid().ToString("N"));
      _endpointRegistry = InterprocessEndpointRegistry.OpenOrCreate(_endpointRegistryDirectory.Name, _endpointRegistryDirectory, rootContainer.Resolve<TimeProvider>());
      _environmentWithoutItsEndpointRegistry = new EnvironmentWithoutTheTestingHostsEndpointRegistry(_tessagesInFlightTracker, registerTransport, configureDomainDatabase);
      _environmentInItsEndpointRegistry = new EnvironmentInTheTestingHostsEndpointRegistry(_environmentWithoutItsEndpointRegistry, _endpointRegistry);
      Environment = _environmentInItsEndpointRegistry;
   }

   ///<summary>Everything <see cref="EndpointHost.Environment"/> gives each endpoint of this host but a place in the host's private<br/>
   /// endpoint registry: the host's tracker of tessages in flight, which its disposal waits on, the transport, and an exactly-once<br/>
   /// endpoint's domain database, when the host was given a binding of it. For an endpoint that discovers as its production<br/>
   /// composition has it discover, such as through a registry of another application's, which the host's endpoints must not<br/>
   /// announce themselves to.</summary>
   ///<remarks>An endpoint built in it as it is discovers nothing, and the host's other endpoints don't find it. So decorate it with<br/>
   /// the endpoint's own discovery, as the production composition decorates its production environment: an<br/>
   /// <see cref="IEndpointEnvironment"/> that delegates to this one, then declares the discovery, such as<br/>
   /// <see cref="EndpointBuilder.DiscoverEndpointsThrough"/> or <see cref="EndpointBuilder.ParticipateIn{TRegistry}"/>. Register<br/>
   /// the endpoint in the decorator through <see cref="EndpointHost.RegisterEndpoint(IExactlyOnceEndpointDeclaration, IEndpointEnvironment)"/>.<br/>
   /// <see cref="EndpointHost.Environment"/> can't be decorated so: an endpoint discovers through exactly one registry, and<br/>
   /// that one already declares the host's.</remarks>
   public IEndpointEnvironment EnvironmentWithoutItsEndpointRegistry
   {
      get
      {
         //review-naming: EnvironmentWithoutItsEndpointRegistry, for the host's environment less its private endpoint registry.
         return _environmentWithoutItsEndpointRegistry;
      }
   }

   ///<summary>Keeps the tommand runner locks of every endpoint this host builds in the folder of the tommand runner locks of tests,<br/>
   /// whatever environment the endpoint is registered in, and however its domain database is bound: never in the folder of the<br/>
   /// account running the tests, which the account's production endpoints use.</summary>
   internal override IEndpointEnvironment EnvironmentToBuildIn(IEndpointEnvironment environmentItIsRegisteredIn) =>
      new EnvironmentWithTheTommandRunnerLocksOfTests(environmentItIsRegisteredIn);

   ///<summary>Builds and owns the root whose registrations its endpoints clone. Register the chosen serializers on
   /// <paramref name="rootBuilder"/>. Supply the transport registration for each endpoint and, when hosting an
   /// exactly-once endpoint, declare its database through <paramref name="configureDomainDatabase"/>, unless the environment the
   /// endpoint is registered in binds it.</summary>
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
   /// keyed by its id, so rebuilding the same endpoint on that root reopens its database. Without
   /// <paramref name="configureDomainDatabase"/>, the environment an exactly-once endpoint is registered in binds its database.</summary>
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

   ///<summary>Awaits every endpoint in this host's endpoint registry remembering every other one there as a peer — mutual first<br/>
   /// contact. <see cref="EndpointHost.StartAsync"/> completes when every endpoint has started; whether the endpoints have<br/>
   /// *discovered each other* is topology convergence, completing at signal latency after the start. A specification whose<br/>
   /// very next act rides that discovery — an exactly-once tevent whose fan-out membership is the remembered subscribers<br/>
   /// (first contact is the boundary: a tevent published before a subscriber was ever met is not owed to it), an assertion<br/>
   /// over peer memory, an ambiguity pin needing every advertising handler visible — awaits this after starting, instead of<br/>
   /// racing the reconciliation. A production composition awaits what it needs through the production surfaces instead:<br/>
   /// readiness for the types it will send to, <c>RequirePeers</c> for best-effort tevents, waiting sends for the rest.</summary>
   ///<remarks>It awaits only the endpoints that take part in the host's private endpoint registry: those built in<br/>
   /// <see cref="EndpointHost.Environment"/>, or in a decorator of it. An endpoint built in<br/>
   /// <see cref="EnvironmentWithoutItsEndpointRegistry"/> is left out, neither awaited nor waited for: it doesn't meet them<br/>
   /// through the host's registry, and whom it meets through the discovery its decorator declares, the host can't know. That<br/>
   /// is the specification's to await.</remarks>
   public async Task AwaitEndpointsHaveMetEachOtherAsync(CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      var endpoints = Endpoints.OfType<Endpoint>().Where(_environmentInItsEndpointRegistry.TakesPartInTheHostsEndpointRegistry).ToList();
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

   ///<summary>Waits until no tessage is in flight in any endpoint of this host, leaving the endpoints running.<br/>
   /// Use it to check that something did not happen, when there is no outcome to await. Where there is one, awaiting<br/>
   /// that specific outcome is the stronger test.</summary>
   ///<remarks>The wait includes delivery, handling and queued tevent observations in this host.<br/>
   /// A best-effort sender waits for the transport acknowledgement or drops the tevent. The subscriber's host counts<br/>
   /// the tevent from arrival until it is handled or dropped, even if the connection ends meanwhile.<br/>
   /// An inbox stops counting a tessage it keeps while its ordering partition is offline, and counts it again when<br/>
   /// the partition comes back online.<br/>
   /// A tessage waiting to be tried again stays in flight if it keeps its place in the handling order. One set aside<br/>
   /// until its next try is due counts again only when it rejoins the line.<br/>
   /// The endpoints stay at rest only while nothing else publishes or brings work back into flight.</remarks>
   ///<param name="timeout">How long to wait before throwing an exception describing the work still in flight.<br/>
   /// Defaults to the same 10 seconds as the wait when disposing the host.</param>
   public Task AwaitEndpointsAtRestAsync(TimeSpan? timeout = null)
   {
      //review-naming: TestingEndpointHost.AwaitEndpointsAtRestAsync matches TestingEndpointHost.DisposeWithoutWaitingForEndpointsToBeAtRestAsync.
      return _tessagesInFlightTracker.AwaitNoTessagesInFlightAsync(timeout is {} duration ? new WaitTimeout(duration) : EndpointsAtRestTimeout);
   }

   ///<summary>Awaits an endpoint of this host marking failed a tessage of type <typeparamref name="TTessage"/>, or of a type<br/>
   /// assignable to it, and returns that failure: the endpoint that marked it, and what its handling failed with. Disposing the<br/>
   /// host then doesn't rethrow it. For a test that means a tessage's handling to fail: awaiting its failure both specifies<br/>
   /// that it fails, and tells the host that the failure was expected. Throws a <see cref="TimeoutException"/> when no such<br/>
   /// failure comes within <paramref name="timeout"/>, 30 seconds unless given.</summary>
   ///<remarks>An endpoint marks a tessage failed once its retry policy gives up on it, so the wait includes the tries the policy<br/>
   /// makes: give the endpoint a policy that gives up soon, such as <see cref="RetryPolicy.GiveUpAfter"/><br/>
   /// <see cref="TimeSpan.Zero"/>. A failure that came before the call is returned at once; each failure is returned once, the<br/>
   /// earliest first, so a test awaits as many as it expects. A failure no test awaited is rethrown as the host is disposed,<br/>
   /// with its other background failures.</remarks>
   ///<remarks>An interface matches every tessage type that implements it, as a subscription does. An exactly-once tevent is<br/>
   /// matched by its own type, whichever publisher wrapper it travels in.</remarks>
   public async Task<HandlingFailure> AwaitHandlingFailureOfAsync<TTessage>(TimeSpan? timeout = null) where TTessage : ITessage
   {
      //review-naming: AwaitHandlingFailureOfAsync, for awaiting the failure a test expects of a tessage's handling.
      var failure = await _tessagesInFlightTracker.AwaitHandlingFailureAsync(typeof(TTessage), new WaitTimeout(timeout ?? HandlingFailureTimeout)).caf();
      return new HandlingFailure(failure.EndpointId, failure.Exception);
   }

   ///<summary>Awaits <paramref name="endpoint"/>, an endpoint of this host, stopping on a fatal failure of its own machinery, and<br/>
   /// returns what its <see cref="IEndpoint.Stopped"/> task faulted with. Disposing the host then doesn't throw it. For a test that<br/>
   /// means an endpoint to stop on a fatal failure: awaiting the stop both specifies that the endpoint stops, and tells the host<br/>
   /// that the stop was expected. Throws a <see cref="TimeoutException"/> when the endpoint hasn't stopped within<br/>
   /// <paramref name="timeout"/>, 30 seconds unless given.</summary>
   ///<remarks>A fatal stop no test awaited is thrown as the host is disposed, with its other background failures: an endpoint that<br/>
   /// stops on a fatal failure a test didn't expect fails the test. A stop that disposal or a call of <see cref="IEndpoint.StopAsync"/><br/>
   /// started is not the endpoint's own: the call that started it throws what it failed on.</remarks>
   ///<exception cref="ArgumentException"><paramref name="endpoint"/> is not an endpoint of this host.</exception>
   ///<exception cref="InvalidOperationException">The endpoint stopped, but not on a fatal failure of its own.</exception>
   public async Task<AggregateException> AwaitFatalStopOfAsync(IEndpoint endpoint, TimeSpan? timeout = null)
   {
      //review-naming: AwaitFatalStopOfAsync, for awaiting the stop on a fatal failure that a test expects of an endpoint.
      var hostedEndpoint = Endpoints.OfType<Endpoint>().SingleOrDefault(it => ReferenceEquals(it, endpoint));
      Contract.Argument.Assert(hostedEndpoint != null, () => "Only the stop of an endpoint of this host can be awaited.");
      var patience = timeout ?? FatalStopTimeout;
      await endpoint.Stopped.WaitAsync(patience).caf(ConfigureAwaitOptions.SuppressThrowing);
      if(!endpoint.Stopped.IsCompleted) throw new TimeoutException($"Endpoint '{hostedEndpoint.Name}' ({hostedEndpoint.Id}) has not stopped within {patience}.");
      Contract.State.Assert(hostedEndpoint.StoppedOnItsOwnFatalFailure,
                            $"Endpoint '{hostedEndpoint.Name}' ({hostedEndpoint.Id}) stopped, but not on a fatal failure of its own. Its Stopped task ended {endpoint.Stopped.Status}: {endpoint.Stopped.Exception}");
      _endpointsWhoseFatalStopsWereAwaited.Locked(it => it.Add(hostedEndpoint));
      return (AggregateException)endpoint.Stopped.Exception!.InnerExceptions.Single();
   }

   ///<summary>What each endpoint of this host that stopped on a fatal failure of its own, and whose stop no call of<br/>
   /// <see cref="AwaitFatalStopOfAsync"/> awaited, stopped on.</summary>
   IReadOnlyList<Exception> FailuresOfTheFatalStopsNoTestAwaited() =>
      _endpointsWhoseFatalStopsWereAwaited.Locked(awaited => Endpoints.OfType<Endpoint>()
                                                                     .Where(it => it.StoppedOnItsOwnFatalFailure && !awaited.Contains(it))
                                                                     .Select(it => it.Stopped.Exception!.InnerExceptions.Single())
                                                                     .ToList());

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
            await AwaitEndpointsAtRestAsync().caf();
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
      unobservedExceptions.AddRange(_tessagesInFlightTracker.ExceptionsOfTheHandlingFailuresNotAwaited());
      unobservedExceptions.AddRange(FailuresOfTheFatalStopsNoTestAwaited());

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
         //   written, which Retried.WhileAnotherProgramHoldsTheFile tries again for. Try again the same way, and name who uses the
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
