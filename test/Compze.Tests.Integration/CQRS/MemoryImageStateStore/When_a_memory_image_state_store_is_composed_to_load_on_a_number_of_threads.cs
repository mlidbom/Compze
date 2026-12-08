using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>What <see cref="MemoryImageStateStoreBuilder.LoadingOnThreads"/> refuses where a memory image state store is composed.</summary>
public class When_a_memory_image_state_store_is_composed_to_load_on_a_number_of_threads
{
   static void Compose(Action<MemoryImageStateStoreBuilder> declare) =>
      TestEnv.DIContainer.CreateTestingContainerBuilder().Registrar.CurrentTestsSerializersIfNotClonedContainer().MemoryImageStateStore(store => declare(store.Taggregate(dependencies => new StoredVocab(dependencies))));

   [PCT] public void zero_threads_are_refused_naming_the_number() =>
      Invoking(() => Compose(store => store.LoadingOnThreads(0))).Must().Throw<ArgumentException>().Which.Message.Must().Contain("0 were declared");

   [PCT] public void declaring_the_threads_twice_is_refused() =>
      Invoking(() => Compose(store => store.LoadingOnThreads(2).LoadingOnThreads(4))).Must().Throw<InvalidOperationException>().Which.Message.Must().Contain("declared twice");
}
