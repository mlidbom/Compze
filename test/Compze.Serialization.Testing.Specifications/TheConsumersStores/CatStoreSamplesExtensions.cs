using Compze.Serialization.Testing.Specifications.TheConsumersDomain;

namespace Compze.Serialization.Testing.Specifications.TheConsumersStores;

///<summary>Serialization samples of the cats that the consumer's <see cref="TheConsumersStores.CatStore"/> persists.</summary>
static class CatStoreSamplesExtensions
{
   extension(ISampledStoresBuilder @this)
   {
      internal ISampledStoresBuilder CatStore() => @this.Add(TheConsumersStores.CatStore.Instance);
   }

   extension(ISerializationSamples @this)
   {
      ///<summary>Lists <paramref name="cat"/> among the samples known by <see cref="Cat"/>'s type id.</summary>
      internal ISerializationSamples Cat(CatSnapshot cat) =>
         @this.Add(TheConsumersStores.CatStore.Instance, SampleValue.IdentifiedByType(cat, storedType: typeof(CatSnapshot), storedClass: typeof(Cat), identifyingType: typeof(Cat)));

      ///<summary>Lists <paramref name="cat"/> among the samples known by the name <paramref name="storedAs"/>.</summary>
      internal ISerializationSamples Cat(string storedAs, CatSnapshot cat) =>
         @this.Add(TheConsumersStores.CatStore.Instance, SampleValue.IdentifiedByName(cat, storedType: typeof(CatSnapshot), storedClass: typeof(Cat), storedAs));
   }
}
