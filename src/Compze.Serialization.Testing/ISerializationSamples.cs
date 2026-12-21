using System.Reflection;
using System.Runtime.CompilerServices;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing;

///<summary>The serialization samples of a specification: what Compze's stores wrote of values of your types, each sample stored in a file<br/>
/// of its own, checked in with your code, and read back by every later build. A change that would prevent a new build from reading what an<br/>
/// earlier build stored, such as a stored member renamed without its stored name declared, then fails the specification, not the first<br/>
/// read in production.</summary>
///<remarks>A specification lists a value of each shape your stores persist, and asserts that every sample reads back:<br/>
/// <code>
/// [Fact] public void What_earlier_builds_stored_reads_back() =&gt;
///    ISerializationSamples.FromFolder("SerializationSamples", types =&gt; types.MapTypesFromAssemblyContaining&lt;VocabNote&gt;())
///                         .Snapshot&lt;VocabNote, VocabSnapshot&gt;(AVocabWithEveryMemberSet())
///                         .Tevent&lt;User&gt;(new UserRegistered(userId, "someone@example.com"))
///                         .Tessage(new RenameVocab(vocabId, "to eat"))
///                         .AssertEachReadsBack();
/// </code></remarks>
public interface ISerializationSamples
{
   ///<summary>The samples stored in <paramref name="folder"/>, beside the specification's source file, of the classes your stores persist in<br/>
   /// the assemblies that <paramref name="declareTypes"/> declares: <see cref="AssertEachReadsBack"/> requires a value listed of each.</summary>
   ///<param name="folder">The folder of the samples, relative to the folder of the specification's source file.</param>
   ///<param name="declareTypes">Declares, as your endpoint and the migration of its domain database declare them, the assemblies of the<br/>
   /// types your stores persist with a type id: a tevent, a tessage, a document, a value behind an interface, and a taggregate class whose<br/>
   /// snapshots are known by its type id. Pass the method that the migration uses, so that no assembly it reads can be missing here.<br/>
   /// Compze's own are declared for you, and no value of their classes is required. Also declare each assembly whose serialized data<br/>
   /// version the samples need to record, even when its mapper maps no types.</param>
   ///<param name="specificationFile">Leave it out: the compiler gives the path of the calling source file.</param>
   static ISerializationSamples FromFolder(string folder,
                                           Func<TypeMapBuilder, TypeMapBuilder> declareTypes,
                                           [CallerFilePath] string specificationFile = "") =>
      _private.SerializationSamples.FromTypeMappings(_private.SampleFolder.GetFolder(folder, specificationFile), declareTypes);

   ///<summary>The samples stored in <paramref name="folder"/>, beside the specification's source file, of snapshots known by a name of their<br/>
   /// class's own, as <see cref="Snapshot{TTaggregate,TSnapshot}(string,TSnapshot)"/> lists them, for stores that persist nothing with a type id<br/>
   /// of yours, such as a memory image state store that persists its snapshots in JSON files.</summary>
   ///<remarks>What is stored with a type id needs its assembly's type mappings:<br/>
   /// see <see cref="FromFolder(string,Func{TypeMapBuilder,TypeMapBuilder},string)"/>.</remarks>
   ///<param name="folder">The folder of the samples, relative to the folder of the specification's source file.</param>
   ///<param name="storedClassAssemblies">The assemblies whose classes your stores persist: <see cref="AssertEachReadsBack"/> requires a<br/>
   /// value listed of each.</param>
   ///<param name="specificationFile">Leave it out: the compiler gives the path of the calling source file.</param>
   static ISerializationSamples FromFolder(string folder,
                                           IEnumerable<Assembly> storedClassAssemblies,
                                           [CallerFilePath] string specificationFile = "") =>
      _private.SerializationSamples.FromAssemblies(_private.SampleFolder.GetFolder(folder, specificationFile), [..storedClassAssemblies]);

   ///<summary>Lists <paramref name="snapshot"/>, a snapshot of a <typeparamref name="TTaggregate"/>, as a memory image state store persists it,<br/>
   /// among the samples of the class, which are known by the class's <see cref="TypeId"/>: renaming or moving the class changes nothing.<br/>
   /// Its sample files are named by the class's name, which is only for reading them.</summary>
   ///<remarks>The class needs a mapping in the type map, in an assembly declared to it through <c>declareTypes</c> of<br/>
   /// <see cref="FromFolder(string,Func{TypeMapBuilder,TypeMapBuilder},string)"/>: listing the snapshot of a class it has no <see cref="TypeId"/> for throws, naming the class. The samples of a class are<br/>
   /// read as the snapshot type the class has when they are read, whatever its type had when they were written.</remarks>
   ISerializationSamples Snapshot<TTaggregate, TSnapshot>(TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull;

   ///<summary>Lists <paramref name="snapshot"/>, a snapshot of a <typeparamref name="TTaggregate"/>, as a memory image state store persists it,<br/>
   /// among the samples of the class it calls <paramref name="storedAs"/>: a name of the class's own that outlives renaming it, such as the<br/>
   /// folder <c>TaggregateFilesBuilder.UseFolder</c> gives the class. Without a name, the samples are known by the class's<br/>
   /// <see cref="TypeId"/>: see <see cref="Snapshot{TTaggregate,TSnapshot}(TSnapshot)"/>.</summary>
   ///<remarks>The samples of a class are known by that name: they are read as the snapshot type the class has when they are read, whatever<br/>
   /// its type had when they were written.</remarks>
   ISerializationSamples Snapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull;

   ///<summary>Lists <paramref name="tevent"/>, a tevent a <typeparamref name="TTaggregate"/> publishes, as the tevent store persists it: wrapped<br/>
   /// as that taggregate class wraps the tevents it publishes.</summary>
   ISerializationSamples Tevent<TTaggregate>(ITaggregateTeventWithIdentity tevent) where TTaggregate : ITaggregate;

   ///<summary>Lists <paramref name="tessage"/>, such as an <see cref="IExactlyOnceTevent"/> or an <see cref="IAtLeastOnceTommand"/>, as an<br/>
   /// endpoint's inbox and outbox store it.</summary>
   ISerializationSamples Tessage(IAtLeastOnceTessage tessage);

   ///<summary>Lists <paramref name="document"/> as the document db stores it.</summary>
   ISerializationSamples Document(object document);

   ///<summary>Asserts that every sample in the folder reads back with nothing lost, that a value is listed of every class your stores<br/>
   /// persist, and that every member today's build writes of a value listed holds a value in some sample. First stores a new sample of each<br/>
   /// value listed whose shape no sample of its type has: the same members holding values, nested the same way, holding values of the same<br/>
   /// types. It then fails, listing the new samples, so that they are committed with the change that made them.</summary>
   ///<remarks>A sample reads back when its type is still known, by its type id or, for a snapshot, by its class's name; when it reads as<br/>
   /// a migration of a domain database would read it, rejecting a member the type no longer has; and when what was read, written again by<br/>
   /// the store, holds every member the sample holds with a value, with an equal value. Member order, formatting, members the sample<br/>
   /// doesn't hold or holds as null, members only today's build writes and members the type names as removed with<br/>
   /// <see cref="Compze.Internals.Serialization.RemovedMembersAttribute"/> make no difference.</remarks>
   ///<remarks>A sample is read at the serialized data versions its file records. These are the versions the assemblies in<br/>
   /// <see cref="ITypeMap.Assemblies"/> declared with <see cref="Compze.SerializedData.SerializedDataVersionAttribute"/> when the sample was stored.<br/>
   /// A member renamed or removed in a later version, as Compze.SerializedData's declarations say, is read as it was stored then, and is no<br/>
   /// loss. A sample whose file records no versions was stored at version 0 of every assembly. A sample stored at a version of an assembly<br/>
   /// below its <see cref="Compze.SerializedData.SerializedDataVersionAttribute.MinimumSupportedVersion"/>, or above the version the build<br/>
   /// declares, doesn't read back.</remarks>
   ///<remarks>The classes your stores persist are, in the assemblies your type mappings declare, or those you name, the taggregates that are<br/>
   /// <see cref="ISnapshotable{TSelf,TSnapshot}"/>, the <see cref="IAtLeastOnceTessage"/>s, which every <see cref="IExactlyOnceTessage"/> is<br/>
   /// too, and the <see cref="ITaggregateTeventWithIdentity"/>s.</remarks>
   ///<remarks>A member holds no value when it holds null, <see cref="Compze.Abstractions.Option{T}.None"/>, or a collection with no items: a<br/>
   /// sample guards only the members it holds values in. A member is its type's, which stores it under its name wherever the type sits: a<br/>
   /// value in it in any sample guards it, so one sample may leave it without a value where another holds one.</remarks>
   ///<remarks>A sample is never written over: one that no longer reads back is fixed in the code, or deleted on purpose.</remarks>
   void AssertEachReadsBack();
}
