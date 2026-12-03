using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting;
using Compze.Internals.Testing;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.SameMachine;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>Cancelling the token of a start (<see cref="IEndpoint.StartAsync"/>, <see cref="IEndpointHost.StartAsync"/>) leaves<br/>
/// no half-started endpoint: the start stops the endpoint, which retracts its address, stops listening and releases its<br/>
/// process lock, before it ends cancelled. A token cancelled once the start has completed changes nothing.</summary>
public class When_the_token_of_a_start_is_cancelled : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   readonly IDependencyInjectionContainer _rootContainer;
   readonly EndpointRegistryInATemporaryDirectory _registry = new();
   readonly List<ExactlyOnceEndpoint> _endpoints = [];
   readonly CancellationTokenSource _startsToken = new();
   PeerWithholdingItsAnswer? _peerWithholdingItsAnswer;
   readonly EndpointId _peerWithholdingItsAnswersId = new(Guid.NewGuid());

   protected When_the_token_of_a_start_is_cancelled() =>
      //One root container for every endpoint the specifications create: the database pool lives in it, so a successor with the
      //same identity joins the same domain database - the one the process lock is held in.
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                              .Build();

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var endpoint in Enumerable.Reverse(_endpoints)) await endpoint.DisposeAsync();
      await _rootContainer.DisposeAsync();
      if(_peerWithholdingItsAnswer != null) await _peerWithholdingItsAnswer.DisposeAsync();
      _registry.Dispose();
      _startsToken.Dispose();
   }

   ///<summary>A new endpoint from <see cref="Discoverer"/>'s declaration, which announces its address to the registry and<br/>
   /// discovers its peers through it.</summary>
   ExactlyOnceEndpoint NewDiscoverer() => Tracked(new Discoverer().Build(_rootContainer.CreateCloneContainerBuilder(), DiscoverersEnvironment));

   ///<summary>A new endpoint from <see cref="Announcer"/>'s declaration, which announces its address to the registry and<br/>
   /// discovers no peers: nothing holds its start.</summary>
   ExactlyOnceEndpoint NewAnnouncer() => Tracked(new Announcer().Build(_rootContainer.CreateCloneContainerBuilder(), AnnouncersEnvironment));

   IEndpointEnvironment DiscoverersEnvironment => new CurrentTestsEnvironment(it => it.ParticipateIn(_registry.Registry));
   IEndpointEnvironment AnnouncersEnvironment => new CurrentTestsEnvironment(it => it.AnnounceAddressTo(_registry.Registry));

   ExactlyOnceEndpoint Tracked(ExactlyOnceEndpoint endpoint)
   {
      _endpoints.Add(endpoint);
      return endpoint;
   }

   ///<summary>Lists a peer in the registry that accepts a discoverer's connection and never answers its discovery request: a<br/>
   /// discoverer's start waits in initial discovery until it is stopped or its token is cancelled.</summary>
   void ListAPeerWithholdingItsAnswerInTheRegistry()
   {
      _peerWithholdingItsAnswer = PeerWithholdingItsAnswer.ListeningOnTheCurrentTestsTransport();
      _registry.Registry.AnnounceEndpointAddress(_peerWithholdingItsAnswersId, _peerWithholdingItsAnswer.Address);
   }

   async Task AwaitTheDiscoveryRequestOfAStartAsync()
   {
      using var patience = new CancellationTokenSource(Patience);
      await _peerWithholdingItsAnswer!.AwaitARequestAsync(patience.Token);
   }

   void RetractThePeerWithholdingItsAnswerFromTheRegistry() => _registry.Registry.RetractEndpointAddress(_peerWithholdingItsAnswersId);

   IReadOnlyList<EndpointAddress> AddressesAnnouncedInTheRegistry => [.._registry.Registry.ServerEndpointAddresses];

   public class before_an_exactly_once_endpoint_is_started_with_it : When_the_token_of_a_start_is_cancelled
   {
      ExactlyOnceEndpoint _endpoint = null!;
      TaskStatus _howTheStartEnded;

      protected override async Task InitializeAsyncInternal()
      {
         _endpoint = NewDiscoverer();
         await _startsToken.CancelAsync();
         _howTheStartEnded = await StatusOnceEndedAsync(_endpoint.StartAsync(_startsToken.Token));
      }

      [PCT] public void the_start_ends_cancelled() => _howTheStartEnded.Must().Be(TaskStatus.Canceled);

      [PCT] public void its_Stopped_task_has_run_to_completion() => _endpoint.Stopped.Status.Must().Be(TaskStatus.RanToCompletion);

      [PCT] public async Task a_successor_built_from_the_same_declaration_starts() =>
         await NewDiscoverer().StartAsync().WaitAsync(Patience);
   }

   public class while_an_exactly_once_endpoints_start_waits_in_initial_discovery_for_a_peers_answer : When_the_token_of_a_start_is_cancelled
   {
      ExactlyOnceEndpoint _endpoint = null!;
      EndpointAddress _addressOfTheEndpoint = null!;
      IReadOnlyList<EndpointAddress> _addressesAnnouncedWhenTheTokenWasCancelled = [];
      TaskStatus _howTheStartEnded;

      protected override async Task InitializeAsyncInternal()
      {
         ListAPeerWithholdingItsAnswerInTheRegistry();
         _endpoint = NewDiscoverer();
         var starting = _endpoint.StartAsync(_startsToken.Token);
         await AwaitTheDiscoveryRequestOfAStartAsync();
         _addressOfTheEndpoint = _endpoint.Address!;
         _addressesAnnouncedWhenTheTokenWasCancelled = AddressesAnnouncedInTheRegistry;
         await _startsToken.CancelAsync();
         _howTheStartEnded = await StatusOnceEndedAsync(starting);
      }

      [PCT] public void the_start_had_announced_the_endpoints_address_when_the_token_was_cancelled() =>
         _addressesAnnouncedWhenTheTokenWasCancelled.Must().Satisfy(it => it.Contains(_addressOfTheEndpoint));

      [PCT] public void the_start_ends_cancelled() => _howTheStartEnded.Must().Be(TaskStatus.Canceled);

      [PCT] public void the_endpoints_address_is_retracted_from_the_registry() =>
         AddressesAnnouncedInTheRegistry.Must().Satisfy(it => !it.Contains(_addressOfTheEndpoint));

      [PCT] public void it_has_no_address() => _endpoint.Address.Must().BeNull();

      [PCT] public void it_is_not_running() => _endpoint.IsRunning.Must().BeFalse();

      [PCT] public void its_Stopped_task_has_run_to_completion() => _endpoint.Stopped.Status.Must().Be(TaskStatus.RanToCompletion);

      [PCT] public async Task starting_it_again_fails_loud_stating_that_a_stopped_endpoint_never_starts_again() =>
         (await InvokingAsync(() => _endpoint.StartAsync()).Must().ThrowAsync<InvalidOperationException>())
           .Which.Message.Must().Contain("a stopped endpoint never starts again");

      public class and_a_successor_built_from_the_same_declaration_then_starts : while_an_exactly_once_endpoints_start_waits_in_initial_discovery_for_a_peers_answer
      {
         ExactlyOnceEndpoint _successor = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RetractThePeerWithholdingItsAnswerFromTheRegistry();
            _successor = NewDiscoverer();
            await _successor.StartAsync().WaitAsync(Patience);
         }

         [PCT] public void the_successor_runs_because_the_cancelled_start_released_the_process_lock() => _successor.IsRunning.Must().BeTrue();
      }
   }

   public class after_an_exactly_once_endpoints_start_completed : When_the_token_of_a_start_is_cancelled
   {
      ExactlyOnceEndpoint _endpoint = null!;

      protected override async Task InitializeAsyncInternal()
      {
         _endpoint = NewDiscoverer();
         await _endpoint.StartAsync(_startsToken.Token).WaitAsync(Patience);
         await _startsToken.CancelAsync();
      }

      [PCT] public void the_endpoint_goes_on_running() => _endpoint.IsRunning.Must().BeTrue();

      [PCT] public void its_address_stays_announced_in_the_registry() =>
         AddressesAnnouncedInTheRegistry.Must().Satisfy(it => it.Contains(_endpoint.Address!));

      [PCT] public async Task a_successor_built_from_the_same_declaration_is_refused_with_EndpointAlreadyRunningInAnotherProcessException() =>
         await InvokingAsync(() => NewDiscoverer().StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
   }

   public class while_a_host_starts_an_endpoint_that_has_started_and_one_that_waits_in_initial_discovery_for_a_peers_answer : When_the_token_of_a_start_is_cancelled
   {
      readonly IEndpointHost _host;
      readonly ExactlyOnceEndpoint _started;
      readonly ExactlyOnceEndpoint _waitingInDiscovery;
      TaskStatus _howTheHostsStartEnded;

      public while_a_host_starts_an_endpoint_that_has_started_and_one_that_waits_in_initial_discovery_for_a_peers_answer()
      {
         _host = EndpointHost.Production.Create(() => _rootContainer.CreateCloneContainerBuilder());
         _started = _host.RegisterEndpoint(new Announcer(), AnnouncersEnvironment);
         _waitingInDiscovery = _host.RegisterEndpoint(new Discoverer(), DiscoverersEnvironment);
      }

      protected override async Task DisposeAsyncInternal()
      {
         await _host.DisposeAsync();
         await base.DisposeAsyncInternal();
      }

      protected override async Task InitializeAsyncInternal()
      {
         ListAPeerWithholdingItsAnswerInTheRegistry();
         var starting = _host.StartAsync(_startsToken.Token);
         await AwaitTheDiscoveryRequestOfAStartAsync();
         await _started.PollAwaitAsync(it => it.IsRunning);
         await _startsToken.CancelAsync();
         _howTheHostsStartEnded = await StatusOnceEndedAsync(starting);
      }

      [PCT] public void the_hosts_start_ends_cancelled() => _howTheHostsStartEnded.Must().Be(TaskStatus.Canceled);

      [PCT] public void both_endpoints_Stopped_tasks_have_run_to_completion() =>
         new { Started = _started.Stopped.Status, WaitingInDiscovery = _waitingInDiscovery.Stopped.Status }
           .Must().DeepEqual(new { Started = TaskStatus.RanToCompletion, WaitingInDiscovery = TaskStatus.RanToCompletion });

      [PCT] public void the_registry_announces_only_the_peer_withholding_its_answer() =>
         AddressesAnnouncedInTheRegistry.Must().Satisfy(it => it.Count == 1 && it[0] == _peerWithholdingItsAnswer!.Address);

      public class and_successors_built_from_both_declarations_then_start : while_a_host_starts_an_endpoint_that_has_started_and_one_that_waits_in_initial_discovery_for_a_peers_answer
      {
         ExactlyOnceEndpoint _startedsSuccessor = null!;
         ExactlyOnceEndpoint _waitingInDiscoverysSuccessor = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RetractThePeerWithholdingItsAnswerFromTheRegistry();
            _startedsSuccessor = NewAnnouncer();
            _waitingInDiscoverysSuccessor = NewDiscoverer();
            await Task.WhenAll(_startedsSuccessor.StartAsync(), _waitingInDiscoverysSuccessor.StartAsync()).WaitAsync(Patience);
         }

         [PCT] public void both_successors_run_because_the_cancelled_start_released_both_process_locks() =>
            new { StartedsSuccessor = _startedsSuccessor.IsRunning, WaitingInDiscoverysSuccessor = _waitingInDiscoverysSuccessor.IsRunning }
              .Must().DeepEqual(new { StartedsSuccessor = true, WaitingInDiscoverysSuccessor = true });
      }
   }

   ///<summary>The status of <paramref name="start"/> once it has ended, or <see cref="Patience"/> later: it shows a start still<br/>
   /// running as well as one that ended.</summary>
   static async Task<TaskStatus> StatusOnceEndedAsync(Task start)
   {
      try { await start.WaitAsync(Patience); }
      catch(Exception exception) when(exception is OperationCanceledException or TimeoutException) {}
      return start.Status;
   }

   ///<summary>The current test's transport protocol, serializer and domain database, plus the endpoint's place in the registry's<br/>
   /// topology.</summary>
   sealed class CurrentTestsEnvironment : IEndpointEnvironment
   {
      readonly Action<EndpointBuilder> _declareItsPlaceInTheTopology;
      internal CurrentTestsEnvironment(Action<EndpointBuilder> declareItsPlaceInTheTopology) => _declareItsPlaceInTheTopology = declareItsPlaceInTheTopology;

      public void Configure(EndpointBuilder builder)
      {
         builder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());
         builder.Serializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
         _declareItsPlaceInTheTopology(builder);
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
         builder.ConfigurePersistence(registrar => registrar.CurrentTestsEndpointPersistence(builder.Configuration.Id.ToString()));
   }

   sealed class Discoverer : ExactlyOnceEndpointDeclaration<Discoverer>, IEndpointIdentity
   {
      public static string Name => nameof(Discoverer);
      public static EndpointId Id { get; } = new(Guid.Parse("5d0f6c1e-93a4-4b1f-8e27-c4a9d2f60b13"));
   }

   sealed class Announcer : ExactlyOnceEndpointDeclaration<Announcer>, IEndpointIdentity
   {
      public static string Name => nameof(Announcer);
      public static EndpointId Id { get; } = new(Guid.Parse("a8e3b742-1f6d-4c95-b0d8-5e7f19c2a6d4"));
   }
}
