using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading.Interprocess.ResourceAccess;
using static Compze.Must.MustActions;
using Compze.Tessaging.Tests.Infrastructure.Hosting;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle;

///<summary>A start that fails once the endpoint has claimed its process lock (<see cref="IEndpoint.StartAsync"/>) leaves no<br/>
/// half-started endpoint: the start stops the endpoint, which retracts its address and stops listening, then throws the failure.<br/>
/// The endpoint holds its process lock until it is disposed, as after any stop. Here the endpoint announces its address to one<br/>
/// registry and discovers its peers through<br/>
/// another, whose file is damaged: the start fails in its first discovery, once it has announced the address.</summary>
public class When_the_registry_an_exactly_once_endpoint_discovers_through_is_unreadable_at_its_start : EndpointStartSpecification
{
   readonly TemporaryEndpointRegistry _unreadableRegistry = new();
   readonly ExactlyOnceEndpoint _endpoint;
   Task _starting = Task.CompletedTask;

   public When_the_registry_an_exactly_once_endpoint_discovers_through_is_unreadable_at_its_start() =>
      _endpoint = CreateEndpoint(new Discoverer(), new MatrixEndpointEnvironment(it => it.AnnounceAddressTo(Registry).DiscoverEndpointsThrough(_unreadableRegistry.Registry)));

   protected override async Task InitializeAsyncInternal()
   {
      _unreadableRegistry.CorruptBackingFile();
      _starting = _endpoint.StartAsync();
      await GetStartupStatusAsync(_starting);
   }

   protected override async Task DisposeAsyncInternal()
   {
      await base.DisposeAsyncInternal();
      _unreadableRegistry.Dispose();
   }

   [PCT] public async Task the_start_throws_the_failure_to_read_that_registry() =>
      await InvokingAsync(() => _starting).Must().ThrowAsync<InterprocessObjectDeserializationException>();

   [PCT] public void the_registry_it_announced_its_address_to_lists_no_address() => AnnouncedAddresses.Must().BeEmpty();

   [PCT] public void it_has_no_address() => _endpoint.Address.Must().BeNull();

   [PCT] public void its_Stopped_task_has_run_to_completion() => _endpoint.Stopped.Status.Must().Be(TaskStatus.RanToCompletion);

   [PCT] public async Task a_successor_built_from_the_same_declaration_is_rejected_since_the_endpoint_holds_its_process_lock_until_it_is_disposed() =>
      await InvokingAsync(() => CreateDiscoverer().StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();

   public class and_it_is_then_disposed_and_a_successor_built_from_the_same_declaration_starts : When_the_registry_an_exactly_once_endpoint_discovers_through_is_unreadable_at_its_start
   {
      ExactlyOnceEndpoint _successor = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _endpoint.DisposeAsync();
         _successor = CreateDiscoverer();
         await _successor.StartAsync().WaitAsync(StartupTimeout);
      }

      [PCT] public void the_successor_runs_because_the_disposal_released_the_process_lock() => _successor.IsRunning.Must().BeTrue();
   }
}
