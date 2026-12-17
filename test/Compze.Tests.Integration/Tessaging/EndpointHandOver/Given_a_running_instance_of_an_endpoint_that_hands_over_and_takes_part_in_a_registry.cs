using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Hosting;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Microsoft.Extensions.Time.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>An instance of an exactly-once endpoint that hands over between processes, and keeps a vocab in its memory image state store, runs,<br/>
/// taking part in a registry of the specification's own. A second instance of the endpoint, which hands over and takes part in the registry<br/>
/// too, is built.</summary>
public abstract class Given_a_running_instance_of_an_endpoint_that_hands_over_and_takes_part_in_a_registry : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;
   readonly FakeTimeProvider _clock = new();
   readonly EndpointRegistryInATemporaryDirectory _registry;
   readonly EntityId _vocabId = new(Guid.NewGuid());

   private protected VocabKeeperInstance TheFirst { get; }
   private protected VocabKeeperInstance TheSecond { get; }

   protected Given_a_running_instance_of_an_endpoint_that_hands_over_and_takes_part_in_a_registry()
   {
      _registry = new EndpointRegistryInATemporaryDirectory(_clock);
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      _root = builder.Build();
      TheFirst = new VocabKeeperInstance(_root, _vocabId, WaitTimeout.Seconds(30), participatesIn: _registry.Registry);
      TheSecond = new VocabKeeperInstance(_root, _vocabId, WaitTimeout.Seconds(30), participatesIn: _registry.Registry);
   }

   protected override async Task InitializeAsyncInternal()
   {
      await TheFirst.Endpoint.StartAsync();
      TheFirst.AddAVocab(_vocabId, "taberu");
   }

   ///<summary>A client's look-up of the endpoint in the registry, begun now.</summary>
   private protected Task<EndpointAddress?> AClientLooksTheEndpointUp() => _registry.Registry.AddressOfAsync(VocabKeeper.Id);

   protected override async Task DisposeAsyncInternal()
   {
      await TheSecond.DisposeAsync();
      await TheFirst.DisposeAsync();
      await _root.DisposeAsync();
      _registry.Dispose();
   }

   public class when_the_first_stops_for_a_successor_that_never_announces : Given_a_running_instance_of_an_endpoint_that_hands_over_and_takes_part_in_a_registry
   {
      [PCT] public async Task a_client_in_another_registry_instance_waits_for_only_the_remaining_time()
      {
         await TheFirst.Endpoint.HandOverToASuccessorAsync(TimeSpan.FromMinutes(3));
         _clock.Advance(TimeSpan.FromMinutes(2));
         using var client = _registry.OpenAnotherInstance();
         using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(10));
         var lookup = client.AddressOfAsync(VocabKeeper.Id, patience.Token);
         _clock.Advance(TimeSpan.FromSeconds(59));
         lookup.IsCompleted.Must().BeFalse();
         _clock.Advance(TimeSpan.FromSeconds(1));
         (await lookup).Must().BeNull();
      }
   }

   ///<summary>The second starts, asking the first for the endpoint, and is held in its work when claimed: once the first has handed itself<br/>
   /// over, and before the second listens. A client then begins to look the endpoint up, and the second is let go on.</summary>
   public class when_the_second_starts_and_a_client_looks_the_endpoint_up_while_the_second_is_held_in_its_work_when_claimed : Given_a_running_instance_of_an_endpoint_that_hands_over_and_takes_part_in_a_registry
   {
      bool _theLookUpHadEndedWhileTheSecondWasHeld;
      EndpointAddress? _theAnswer;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         TheSecond.WorkWhenClaimed.Close();
         Task starting = Task.CompletedTask;
         Task<EndpointAddress?>? lookUp = null;
         try
         {
            starting = TheSecond.Endpoint.StartAsync();
            await TheSecond.WorkWhenClaimed.AwaitQueueLengthEqualToAsync(1);
            await TheFirst.Endpoint.Stopped;
            lookUp = AClientLooksTheEndpointUp();
            _theLookUpHadEndedWhileTheSecondWasHeld = lookUp.IsCompleted;
         }
         finally
         {
            TheSecond.WorkWhenClaimed.Open();
            await starting;
         }

         _theAnswer = await lookUp;
      }

      [PCT] public void the_client_waits_for_the_second_and_gets_its_address() =>
         (_theLookUpHadEndedWhileTheSecondWasHeld, _theAnswer).Must().Be((false, TheSecond.Endpoint.Address));
   }
}
