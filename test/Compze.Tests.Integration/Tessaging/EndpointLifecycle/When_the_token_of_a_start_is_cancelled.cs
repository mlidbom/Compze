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
/// no half-started endpoint: the start stops the endpoint, which retracts its address and stops listening, before it ends<br/>
/// cancelled. The endpoint keeps its process lock until it is disposed, as after any stop. A token cancelled once the start has<br/>
/// completed changes nothing.</summary>
public class When_the_token_of_a_start_is_cancelled : EndpointStartSpecification
{
   readonly CancellationTokenSource _startsToken = new();
   PeerWithholdingItsAnswer? _peerWithholdingItsAnswer;
   readonly EndpointId _peerWithholdingItsAnswersId = new(Guid.NewGuid());

   protected override async Task DisposeAsyncInternal()
   {
      await base.DisposeAsyncInternal();
      if(_peerWithholdingItsAnswer != null) await _peerWithholdingItsAnswer.DisposeAsync();
      _startsToken.Dispose();
   }

   ///<summary>Lists a peer in the registry that accepts a discoverer's connection and never answers its discovery request: a<br/>
   /// discoverer's start waits in initial discovery until it is stopped or its token is cancelled.</summary>
   void ListAPeerWithholdingItsAnswerInTheRegistry()
   {
      _peerWithholdingItsAnswer = PeerWithholdingItsAnswer.ListeningOnTheCurrentTestsTransport();
      Registry.AnnounceEndpointAddress(_peerWithholdingItsAnswersId, _peerWithholdingItsAnswer.Address);
   }

   async Task AwaitTheDiscoveryRequestOfAStartAsync()
   {
      using var patience = new CancellationTokenSource(Patience);
      await _peerWithholdingItsAnswer!.AwaitARequestAsync(patience.Token);
   }

   void RetractThePeerWithholdingItsAnswerFromTheRegistry() => Registry.RetractEndpointAddress(_peerWithholdingItsAnswersId, _peerWithholdingItsAnswer!.Address);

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

      [PCT] public async Task a_successor_built_from_the_same_declaration_is_refused_since_the_endpoint_keeps_its_process_lock_until_it_is_disposed() =>
         await InvokingAsync(() => NewDiscoverer().StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();

      public class and_it_is_then_disposed_and_a_successor_built_from_the_same_declaration_starts : while_an_exactly_once_endpoints_start_waits_in_initial_discovery_for_a_peers_answer
      {
         ExactlyOnceEndpoint _successor = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RetractThePeerWithholdingItsAnswerFromTheRegistry();
            await _endpoint.DisposeAsync();
            _successor = NewDiscoverer();
            await _successor.StartAsync().WaitAsync(Patience);
         }

         [PCT] public void the_successor_runs_because_the_disposal_released_the_process_lock() => _successor.IsRunning.Must().BeTrue();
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
         _host = EndpointHost.Production.Create(() => RootContainer.CreateCloneContainerBuilder());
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

      public class and_the_host_is_then_disposed_and_successors_built_from_both_declarations_start : while_a_host_starts_an_endpoint_that_has_started_and_one_that_waits_in_initial_discovery_for_a_peers_answer
      {
         ExactlyOnceEndpoint _startedsSuccessor = null!;
         ExactlyOnceEndpoint _waitingInDiscoverysSuccessor = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            RetractThePeerWithholdingItsAnswerFromTheRegistry();
            await _host.DisposeAsync();
            _startedsSuccessor = NewAnnouncer();
            _waitingInDiscoverysSuccessor = NewDiscoverer();
            await Task.WhenAll(_startedsSuccessor.StartAsync(), _waitingInDiscoverysSuccessor.StartAsync()).WaitAsync(Patience);
         }

         [PCT] public void both_successors_run_because_the_hosts_disposal_released_both_process_locks() =>
            new { StartedsSuccessor = _startedsSuccessor.IsRunning, WaitingInDiscoverysSuccessor = _waitingInDiscoverysSuccessor.IsRunning }
              .Must().DeepEqual(new { StartedsSuccessor = true, WaitingInDiscoverysSuccessor = true });
      }
   }
}
