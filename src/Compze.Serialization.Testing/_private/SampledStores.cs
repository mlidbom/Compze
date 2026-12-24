using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Serialization.Testing._private;

///<summary>The stores a specification declares, each known by its <see cref="ISampledStore.SampleKind"/>, in the order declared.</summary>
sealed class SampledStores : ISampledStoresBuilder
{
   readonly List<ISampledStore> _stores = [];

   ///<summary>The stores <paramref name="declareStores"/> declares: at least one.</summary>
   internal static SampledStores From(Action<ISampledStoresBuilder> declareStores)
   {
      var stores = new SampledStores();
      declareStores(stores);
      Argument.Assert(stores._stores.Count > 0, $"No store is declared, so the samples would guard nothing. Declare each store that persists your types, such as stores => stores.Tessaging(), with the method of the store's testing package.");
      return stores;
   }

   public ISampledStoresBuilder Add(ISampledStore store)
   {
      Argument.Assert(Find(store.SampleKind) is null, $"Two stores are declared whose values are called {store.SampleKind}. Declare each store once.");
      _stores.Add(store);
      return this;
   }

   internal IReadOnlyList<ISampledStore> All => _stores;

   ///<summary>The declared store whose values are called <paramref name="sampleKind"/>, or null if none is declared.</summary>
   internal ISampledStore? Find(string sampleKind) => _stores.SingleOrDefault(it => it.SampleKind == sampleKind);
}
