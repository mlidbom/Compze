using System.Reflection;
using System.Runtime.CompilerServices;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.Tevents;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson.Testing;

///<summary>The serialization samples of a specification: what Compze's stores wrote of values of your types, each sample kept in a file<br/>
/// of its own, checked in with your code, and read back by every later build. A change that would keep a new build from reading what an<br/>
/// earlier build stored, such as a stored member renamed without keeping its stored name, then fails the specification, not the first<br/>
/// read in production.</summary>
///<remarks>A specification lists a value of each shape your stores keep, and asserts that every sample reads back:<br/>
/// <code>
/// [Fact] public void What_earlier_builds_stored_reads_back() =&gt;
///    ISerializationSamples.In("SerializationSamples", [typeof(VocabNote).Assembly], types =&gt; types.MapTypesFromAssemblyContaining&lt;VocabNote&gt;())
///                         .Snapshot&lt;VocabNote, VocabSnapshot&gt;("vocab", AVocabWithEveryMemberSet())
///                         .Tevent&lt;User&gt;(new UserRegistered(userId, "someone@example.com"))
///                         .Tessage(new RenameVocab(vocabId, "to eat"))
///                         .AssertEachReadsBack();
/// </code></remarks>
public interface ISerializationSamples
{
   ///<summary>The samples kept in <paramref name="folder"/>, beside the specification's source file, of the classes your stores keep in<br/>
   /// <paramref name="assembliesOfTheStoredClasses"/>.</summary>
   ///<param name="folder">The folder of the samples, relative to the folder of the specification's source file.</param>
   ///<param name="assembliesOfTheStoredClasses">The assemblies whose classes your stores keep: <see cref="AssertEachReadsBack"/> requires a<br/>
   /// value listed of each.</param>
   ///<param name="declareTypes">Declares, as your endpoint declares them, the assemblies of the types the samples hold with a type id: a<br/>
   /// tevent, a tessage, a document, and a value behind an interface. Compze's own are declared for you. A consumer whose stored values hold<br/>
   /// no type of its own with a type id, such as one that stores only snapshots, leaves it out.</param>
   ///<param name="specificationFile">Leave it out: the compiler gives the path of the calling source file.</param>
   static ISerializationSamples In(string folder,
                                   IEnumerable<Assembly> assembliesOfTheStoredClasses,
                                   Func<TypeMapBuilder, TypeMapBuilder>? declareTypes = null,
                                   [CallerFilePath] string specificationFile = "") =>
      new _private.SerializationSamples(_private.TheSamplesFolder.Of(folder, specificationFile), [..assembliesOfTheStoredClasses], declareTypes ?? (types => types));

   ///<summary>Lists <paramref name="snapshot"/>, a snapshot of a <typeparamref name="TTaggregate"/>, as a memory image state store keeps it<br/>
   /// in the folder or the table of the class it calls <paramref name="storedAs"/>: the name that <c>TaggregateFilesBuilder.FolderOf</c><br/>
   /// or <c>TaggregateRowsBuilder.ClassNamed</c> gives the class.</summary>
   ///<remarks>The samples of a class are known by that name, as the store knows its files or rows by it: they are read as the snapshot type<br/>
   /// the class has when they are read, whatever its type had when they were written.</remarks>
   ISerializationSamples Snapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull;

   ///<summary>Lists <paramref name="tevent"/>, a tevent a <typeparamref name="TTaggregate"/> publishes, as the tevent store keeps it: wrapped<br/>
   /// as that taggregate class wraps the tevents it publishes.</summary>
   ISerializationSamples Tevent<TTaggregate>(ITaggregateTeventWithIdentity tevent) where TTaggregate : ITaggregate;

   ///<summary>Lists <paramref name="tessage"/> as an endpoint's inbox and outbox keep it.</summary>
   ISerializationSamples Tessage(IExactlyOnceTessage tessage);

   ///<summary>Lists <paramref name="document"/> as the document db keeps it.</summary>
   ISerializationSamples Document(object document);

   ///<summary>Asserts that every sample in the folder reads back with nothing lost, that a value is listed of every class your stores<br/>
   /// keep, and that every member today's build writes of a value listed holds a value in some sample. First keeps a new sample of each value listed whose shape no sample of its type has: the same members holding values, nested<br/>
   /// the same way, holding values of the same types. It then fails, listing the new samples, so that they are committed with the change<br/>
   /// that made them.</summary>
   ///<remarks>A sample reads back when its type is still known, by its type id or, for a snapshot, by its class's name; when it reads as<br/>
   /// the store would read it, refusing a member the type no longer has; and when what was read, written again, holds every member the<br/>
   /// sample holds with a value, with an equal value. Member order, formatting, members the sample doesn't hold or holds as null, members<br/>
   /// only today's build writes and members the type names as removed with<br/>
   /// <see cref="Compze.Abstractions.Serialization.RemovedMembersAttribute"/> make no difference.</remarks>
   ///<remarks>The classes your stores keep are, in the assemblies of the stored classes, the taggregates that are<br/>
   /// <see cref="ISnapshotable{TSelf,TSnapshot}"/>, the <see cref="IExactlyOnceTessage"/>s and the <see cref="ITaggregateTeventWithIdentity"/>s.</remarks>
   ///<remarks>A member holds no value when it holds null, <see cref="Compze.Abstractions.Option{T}.None"/>, or a collection with no items: a<br/>
   /// sample guards only the members it holds values in. A member is its type's, which stores it under its name wherever the type sits: a<br/>
   /// value in it in any sample guards it, so one sample may leave it without a value where another holds one.</remarks>
   ///<remarks>A sample is never written over: one that no longer reads back is fixed in the code, or deleted on purpose.</remarks>
   void AssertEachReadsBack();
}
