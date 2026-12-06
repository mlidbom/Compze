using Compze.Hosting.SameMachine;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using static Compze.Tests.Integration.Tessaging.EndpointLifecycle.TwoInstancesOfABestEffortEndpoint.InstancesOfOneEndpoint;

// ReSharper disable InconsistentNaming for testing
#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle.TwoInstancesOfABestEffortEndpoint;

///<summary>Two instances of a best-effort endpoint start at once, and the older one announces its address last: the newer<br/>
/// instance is built after the older one, and started before it. Both participate in one <see cref="InterprocessEndpointRegistry"/>,<br/>
/// which lists one address for an endpoint, the one announced last. So the registry lists the older instance, and only the<br/>
/// newer instance can meet the other.</summary>
public class When_the_older_of_two_instances_starting_at_once_announces_its_address_last : UniversalTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
   ///<summary>An instance is newer by the millisecond it was created in, and by chance within one millisecond: a pause this long<br/>
   /// between building the two instances makes the one built second the newer for certain.</summary>
   static readonly TimeSpan PauseThatMakesTheSecondInstanceTheNewer = TimeSpan.FromMilliseconds(10);

   readonly EndpointRegistryInATemporaryDirectory _registry = new();
   readonly List<BestEffortEndpoint> _endpoints = [];
   BestEffortEndpoint _olderInstance = null!;
   BestEffortEndpoint _newerInstance = null!;
   EndpointAddress _addressOfTheNewerInstance = null!;
   Task _theOlderInstancesStart = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _olderInstance = BuildParticipatingInTheRegistry(new OlderInstanceDeclaration());
      await Task.Delay(PauseThatMakesTheSecondInstanceTheNewer);
      _newerInstance = BuildParticipatingInTheRegistry(new NewerInstanceDeclaration());

      await _newerInstance.StartAsync();
      _addressOfTheNewerInstance = _newerInstance.Address!;
      //The older instance stops in its start when it meets the newer one there, and on a fatal failure when it meets it later.
      _theOlderInstancesStart = _olderInstance.StartAsync();
      await _theOlderInstancesStart.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      await _olderInstance.Stopped.WaitAsync(Patience).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
   }

   BestEffortEndpoint BuildParticipatingInTheRegistry(IBestEffortEndpointDeclaration declaration)
   {
      var endpoint = declaration.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), CurrentTestsBestEffortEnvironment.ParticipatingIn(_registry.Registry));
      _endpoints.Add(endpoint);
      return endpoint;
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var endpoint in _endpoints) await endpoint.DisposeAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); //The older instance's disposal throws what stopped it.
      _registry.Dispose();
   }

   ///<summary>The messages of what failed the older instance's start, or else of what it stopped on.</summary>
   IReadOnlyList<string> MessagesOfWhatStoppedTheOlderInstance =>
      _theOlderInstancesStart.Exception is {} startFailure ? [..startFailure.Flatten().InnerExceptions.Select(it => it.Message)] : MessagesOfWhatStopped(_olderInstance);

   [PCT] public void the_older_instance_is_not_running() => _olderInstance.IsRunning.Must().BeFalse();

   [PCT] public void what_stopped_it_says_that_a_newer_instance_at_the_newer_instances_address_supersedes_it() =>
      MessagesOfWhatStoppedTheOlderInstance.Must().Satisfy(it => it.Any(message => message.Contains($"a newer instance of it runs at {_addressOfTheNewerInstance.Uri}, and supersedes this one", StringComparison.Ordinal)));

   [PCT] public void the_newer_instance_runs_on() => new { _newerInstance.IsRunning, HasStopped = _newerInstance.Stopped.IsCompleted }.Must().Satisfy(it => it.IsRunning && !it.HasStopped);
}
