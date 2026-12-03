using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

///<summary>A start that fails once the endpoint has claimed its process lock (<see cref="IEndpoint.StartAsync"/>) leaves no<br/>
/// half-started endpoint: the start stops the endpoint, which retracts its address, stops listening and releases its process<br/>
/// lock, then throws the failure. Here the failure is an announcer's, declared after the registry: the registry has been told<br/>
/// the endpoint's address when the announcer fails.</summary>
public class When_announcing_its_address_fails_during_an_exactly_once_endpoints_start : EndpointStartSpecification
{
   readonly AnnouncerThatFails _announcerThatFails;
   readonly ExactlyOnceEndpoint _endpoint;
   Task _starting = Task.CompletedTask;

   public When_announcing_its_address_fails_during_an_exactly_once_endpoints_start()
   {
      _announcerThatFails = new AnnouncerThatFails(Registry);
      _endpoint = NewEndpoint(new Discoverer(), new CurrentTestsEnvironment(it => it.ParticipateIn(Registry).AnnounceAddressTo(_announcerThatFails)));
   }

   protected override async Task InitializeAsyncInternal()
   {
      _starting = _endpoint.StartAsync();
      await StatusOnceEndedAsync(_starting);
   }

   [PCT] public async Task the_start_throws_the_announcers_failure() =>
      (await InvokingAsync(() => _starting).Must().ThrowAsync<IOException>()).Which.Message.Must().Be(AnnouncerThatFails.FailureMessage);

   [PCT] public void the_registry_had_been_told_the_address_when_the_announcer_failed() =>
      _announcerThatFails.AddressesAnnouncedInTheRegistryWhenItFailed.Must().Satisfy(it => it.Contains(_announcerThatFails.AddressItWasToldOf!));

   [PCT] public void the_address_the_registry_was_told_is_retracted_from_it() =>
      AddressesAnnouncedInTheRegistry.Must().Satisfy(it => !it.Contains(_announcerThatFails.AddressItWasToldOf!));

   [PCT] public void it_has_no_address() => _endpoint.Address.Must().BeNull();

   [PCT] public void its_Stopped_task_has_run_to_completion() => _endpoint.Stopped.Status.Must().Be(TaskStatus.RanToCompletion);

   public class and_a_successor_built_from_the_same_declaration_then_starts : When_announcing_its_address_fails_during_an_exactly_once_endpoints_start
   {
      ExactlyOnceEndpoint _successor = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _successor = NewDiscoverer();
         await _successor.StartAsync().WaitAsync(Patience);
      }

      [PCT] public void the_successor_runs_because_the_failed_start_released_the_process_lock() => _successor.IsRunning.Must().BeTrue();
   }

   ///<summary>An announcer that fails every announcement, such as one whose registry is unreachable, after recording the<br/>
   /// address it was told of and the addresses <paramref name="registry"/> then held.</summary>
   sealed class AnnouncerThatFails(IEndpointRegistry registry) : IEndpointAddressAnnouncer
   {
      internal const string FailureMessage = "The announcer's registry is unreachable.";
      readonly IEndpointRegistry _registry = registry;
      internal EndpointAddress? AddressItWasToldOf { get; private set; }
      internal IReadOnlyList<EndpointAddress> AddressesAnnouncedInTheRegistryWhenItFailed { get; private set; } = [];

      public void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address)
      {
         AddressItWasToldOf = address;
         AddressesAnnouncedInTheRegistryWhenItFailed = [.._registry.ServerEndpointAddresses];
         throw new IOException(FailureMessage);
      }

      public void RetractEndpointAddress(EndpointId endpointId) {}
   }
}
