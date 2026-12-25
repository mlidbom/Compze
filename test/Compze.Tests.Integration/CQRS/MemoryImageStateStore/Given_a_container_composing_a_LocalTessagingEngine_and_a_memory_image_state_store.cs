using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>What a taggregate of the store publishes, the engine delivers to the container's own handlers, within the unit of work.</summary>
public class Given_a_container_composing_a_LocalTessagingEngine_and_a_memory_image_state_store : UniversalTestBase
{
   readonly List<IStoredVocabTevent> _taggregateInterfaceDeliveries = [];
   readonly List<IStoredVocabTevent<IStoredVocabTevent>> _wrappedTaggregateInterfaceDeliveries = [];
   readonly IDependencyInjectionContainer _container;

   public Given_a_container_composing_a_LocalTessagingEngine_and_a_memory_image_state_store()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      //A taggregate's tevent declares no delivery guarantee of its own, so synchronous handlers subscribe to it, and the taggregate publishes it synchronously.
      builder.Registrar.RequireIntegrationTestTypeMappings()
                       .MemoryImageStateStore(store => store.HoldInMemoryOnly(memory => memory.Taggregate(dependencies => new StoredVocab(dependencies))))
                       .LocalTessagingEngine(engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
                          .ForTevent((IStoredVocabTevent tevent) => _taggregateInterfaceDeliveries.Add(tevent))
                          .ForTevent((IStoredVocabTevent<IStoredVocabTevent> wrappedTevent) => _wrappedTaggregateInterfaceDeliveries.Add(wrappedTevent))));
      _container = builder.Build();
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   public class after_a_taggregate_of_the_store_publishes_a_tevent : Given_a_container_composing_a_LocalTessagingEngine_and_a_memory_image_state_store
   {
      public after_a_taggregate_of_the_store_publishes_a_tevent() =>
         _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => StoredVocab.Create(unitOfWork.TaggregateStoreUpdater(), EntityId.New(), "taberu"));

      [PCT] public void the_subscriber_to_the_taggregates_tevent_interface_receives_the_tevent_the_taggregate_published() =>
         _taggregateInterfaceDeliveries.Single().Must().Satisfy(it => it is IStoredVocabTevent.Created { Question: "taberu" });

      [PCT] public void the_subscriber_to_the_taggregates_wrapper_tevent_interface_receives_the_wrapper_of_that_same_tevent() =>
         _wrappedTaggregateInterfaceDeliveries.Single().Tevent.Must().ReferenceEqual(_taggregateInterfaceDeliveries.Single());
   }
}
