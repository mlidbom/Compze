using System.Reflection;
using System.Runtime.CompilerServices;
using Compze.TypeIdentifiers;

namespace Compze.StoredFormats.Specifications.DividedSamplesDesign;

//wip: The design of the divided Compze.Serialization.Testing, for review: signatures only. This folder is deleted once the packages have it.
//   This file and ISampledStore.cs are the core, the package Compze.Serialization.Testing, which references no store.
//   StoreParts.cs has what each store's testing package adds.

///<summary>The serialization samples of a specification, as today's: what the declared stores wrote of values of your types, each sample<br/>
/// stored in a file of its own, and read back by every later build.</summary>
///<remarks>What is new is <c>declareStores</c>, which is required, so that a specification can't leave out which stores it covers:<br/>
/// <code>
/// ISerializationSamples.FromFolder("SerializationSamples",
///                                  types =&gt; types.MapTypesFromAssemblyContaining&lt;Order&gt;(),
///                                  stores =&gt; stores.MemoryImageStateStore().Tessaging())
///                      .Snapshot&lt;Order, OrderSnapshot&gt;("order", AnOrderWithEveryMemberSet())
///                      .Tessage(new ShipOrder(orderId, "Posten"))
///                      .AssertEachReadsBack();
/// </code></remarks>
interface ISerializationSamples
{
   ///<summary>The samples stored in <paramref name="folder"/>, of the classes that the stores <paramref name="declareStores"/> declares<br/>
   /// persist in the assemblies that <paramref name="declareTypes"/> declares.</summary>
   static ISerializationSamples FromFolder(string folder,
                                           Func<TypeMapBuilder, TypeMapBuilder> declareTypes,
                                           Action<ISampledStoresBuilder> declareStores,
                                           [CallerFilePath] string specificationFile = "") => throw new NotImplementedException();

   ///<summary>The samples stored in <paramref name="folder"/>, of the classes that the stores <paramref name="declareStores"/> declares<br/>
   /// persist in <paramref name="storedClassAssemblies"/>, for stores that persist nothing with a type id of yours.</summary>
   static ISerializationSamples FromFolder(string folder,
                                           IEnumerable<Assembly> storedClassAssemblies,
                                           Action<ISampledStoresBuilder> declareStores,
                                           [CallerFilePath] string specificationFile = "") => throw new NotImplementedException();

   ///<summary>Lists <paramref name="value"/> as <paramref name="store"/> persists it. Each store's package has a method that reads better,<br/>
   /// such as <c>Snapshot</c> or <c>Tessage</c>, which calls this one.</summary>
   ///<exception cref="ArgumentException"><paramref name="store"/> isn't among the declared stores.</exception>
   ISerializationSamples Add(ISampledStore store, SampleValue value);

   ///<summary>Asserts what it asserts today, for the declared stores: that every sample in the folder reads back with nothing lost, that a<br/>
   /// value is listed of every class a declared store persists, and that every member written of a value listed holds a value in some sample.</summary>
   ///<remarks>It also fails for a sample of a store that isn't declared, so removing a declaration can't leave samples unread.</remarks>
   void AssertEachReadsBack();
}

///<summary>Declares the stores whose samples a specification has. Each store's package adds a method for its store.</summary>
interface ISampledStoresBuilder
{
   ISampledStoresBuilder Add(ISampledStore store);
}
