using System.Reflection;
using System.Runtime.CompilerServices;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing;

///<summary>The serialization samples of a specification: what your stores wrote of values of your types, each sample stored in a file<br/>
/// of its own, checked in with your code, and read back by every later build. A change that would prevent a new build from reading what an<br/>
/// earlier build stored, such as a stored member renamed without its stored name declared, then fails the specification, not the first<br/>
/// read in production.</summary>
///<remarks>A specification declares its stores, lists a value of each shape they persist, and asserts that every sample reads back. Each store's<br/>
/// testing package adds the method that declares the store and the methods that list its values:<br/>
/// <code>
/// [Fact] public void What_earlier_builds_stored_reads_back() =&gt;
///    ISerializationSamples.FromFolder("SerializationSamples",
///                                     types =&gt; types.MapTypesFromAssemblyContaining&lt;VocabNote&gt;(),
///                                     stores =&gt; stores.MemoryImageStateStore().Tessaging())
///                         .Snapshot&lt;VocabNote, VocabSnapshot&gt;(AVocabWithEveryMemberSet())
///                         .Tessage(new RenameVocab(vocabId, "to eat"))
///                         .AssertEachReadsBack();
/// </code></remarks>
public interface ISerializationSamples
{
   ///<summary>The samples stored in <paramref name="folder"/>, beside the specification's source file, of the classes that the stores<br/>
   /// <paramref name="declareStores"/> declares persist in the assemblies that <paramref name="declareTypes"/> declares:<br/>
   /// <see cref="AssertEachReadsBack"/> requires a value listed of each.</summary>
   ///<param name="folder">The folder of the samples, relative to the folder of the specification's source file.</param>
   ///<param name="declareTypes">Declares, as your endpoint and the migration of its domain database declare them, the assemblies of the<br/>
   /// types your stores persist with a type id: a tevent, a tessage, a document, a value behind an interface, and a taggregate class whose<br/>
   /// snapshots are known by its type id. Pass the method that the migration uses, so that no assembly it reads can be missing here.<br/>
   /// Those the declared stores require are declared for you, and no value of their classes is required. Also declare each assembly whose<br/>
   /// serialized data version the samples need to record, even when its mapper maps no types.</param>
   ///<param name="declareStores">Declares every store that persists your types, with the methods of the stores' testing packages. A sample of a<br/>
   /// store that isn't declared fails <see cref="AssertEachReadsBack"/>.</param>
   ///<param name="specificationFile">Leave it out: the compiler gives the path of the calling source file.</param>
   static ISerializationSamples FromFolder(string folder,
                                           Func<TypeMapBuilder, TypeMapBuilder> declareTypes,
                                           Action<ISampledStoresBuilder> declareStores,
                                           [CallerFilePath] string specificationFile = "") =>
      _private.SerializationSamples.FromTypeMappings(_private.SampleFolder.GetFolder(folder, specificationFile), declareTypes, _private.SampledStores.From(declareStores));

   ///<summary>The samples stored in <paramref name="folder"/>, beside the specification's source file, of the classes that the stores<br/>
   /// <paramref name="declareStores"/> declares persist in <paramref name="storedClassAssemblies"/>, for stores that persist nothing with a<br/>
   /// type id of yours, such as a memory image state store that persists its snapshots in JSON files.</summary>
   ///<remarks>What is stored with a type id needs its assembly's type mappings: see<br/>
   /// <see cref="FromFolder(string,Func{TypeMapBuilder,TypeMapBuilder},Action{ISampledStoresBuilder},string)"/>.</remarks>
   ///<param name="folder">The folder of the samples, relative to the folder of the specification's source file.</param>
   ///<param name="storedClassAssemblies">The assemblies whose classes your stores persist: <see cref="AssertEachReadsBack"/> requires a<br/>
   /// value listed of each.</param>
   ///<param name="declareStores">Declares every store that persists your types, with the methods of the stores' testing packages. A sample of a<br/>
   /// store that isn't declared fails <see cref="AssertEachReadsBack"/>.</param>
   ///<param name="specificationFile">Leave it out: the compiler gives the path of the calling source file.</param>
   static ISerializationSamples FromFolder(string folder,
                                           IEnumerable<Assembly> storedClassAssemblies,
                                           Action<ISampledStoresBuilder> declareStores,
                                           [CallerFilePath] string specificationFile = "") =>
      _private.SerializationSamples.FromAssemblies(_private.SampleFolder.GetFolder(folder, specificationFile), [..storedClassAssemblies], _private.SampledStores.From(declareStores));

   ///<summary>Lists <paramref name="value"/> as <paramref name="store"/> persists it. Each store's testing package has methods that read better,<br/>
   /// such as <c>Snapshot</c> and <c>Tessage</c>, and call this one.</summary>
   ///<exception cref="ArgumentException"><paramref name="store"/> isn't among the declared stores.</exception>
   ISerializationSamples Add(ISampledStore store, SampleValue value);

   ///<summary>Asserts that every sample in the folder reads back with nothing lost, that a value is listed of every class each declared store<br/>
   /// persists, and that every member today's build writes of a value listed holds a value in some sample. First stores a new sample of each<br/>
   /// value listed whose shape no sample of its type has: the same members holding values, nested the same way, holding values of the same<br/>
   /// types. It then fails, listing the new samples, so that they are committed with the change that made them.</summary>
   ///<remarks>A sample reads back when its store is declared; when its type is still known, by its type id or by the name a value is listed by;<br/>
   /// when it reads as a migration of a domain database would read it, rejecting a member the type no longer has; and when what was read,<br/>
   /// written again by the store, holds every member the sample holds with a value, with an equal value. Member order, formatting, members<br/>
   /// the sample doesn't hold or holds as null, members only today's build writes and members the type names as removed with<br/>
   /// <see cref="Compze.Internals.Serialization.RemovedMembersAttribute"/> make no difference.</remarks>
   ///<remarks>A sample is read at the serialized data versions its file records. These are the versions the assemblies in<br/>
   /// <see cref="ITypeMap.Assemblies"/> declared with <see cref="Compze.SerializedData.SerializedDataVersionAttribute"/> when the sample was stored.<br/>
   /// A member renamed or removed in a later version, as Compze.SerializedData's declarations say, is read as it was stored then, and is no<br/>
   /// loss. A sample whose file records no versions was stored at version 0 of every assembly. A sample stored at a version of an assembly<br/>
   /// below its <see cref="Compze.SerializedData.SerializedDataVersionAttribute.MinimumSupportedVersion"/>, or above the version the build<br/>
   /// declares, doesn't read back.</remarks>
   ///<remarks>The classes a store persists are those its <see cref="ISampledStore.IsStoredClass"/> says, in the assemblies your type mappings<br/>
   /// declare, or those you name. A class that two declared stores persist needs a value listed for each, since each writes it in its own way.</remarks>
   ///<remarks>A member holds no value when it holds null, an <c>Option&lt;T&gt;.None</c>, or a collection with no items: a sample guards only the<br/>
   /// members it holds values in. A member is its type's, which stores it under its name wherever the type sits: a value in it in any sample<br/>
   /// guards it, so one sample may leave it without a value where another holds one.</remarks>
   ///<remarks>A sample is never written over: one that no longer reads back is fixed in the code, or deleted on purpose.</remarks>
   void AssertEachReadsBack();
}
