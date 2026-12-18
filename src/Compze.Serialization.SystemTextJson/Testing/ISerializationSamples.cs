using System.Runtime.CompilerServices;
using Compze.Tessaging.TessageTypes;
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
///    ISerializationSamples.In("SerializationSamples", types =&gt; types.MapTypesFromAssemblyContaining&lt;VocabNote&gt;())
///                         .Snapshot&lt;VocabNote, VocabSnapshot&gt;("vocab", AVocabWithEveryMemberSet())
///                         .Tessage(new RenameVocab(vocabId, "to eat"))
///                         .AssertEachReadsBack();
/// </code></remarks>
public interface ISerializationSamples
{
   ///<summary>The samples kept in <paramref name="folder"/>, beside the specification's source file, of values of the types that<br/>
   /// <paramref name="declareTypes"/> declares, as your endpoint declares them.</summary>
   ///<param name="folder">The folder of the samples, relative to the folder of the specification's source file.</param>
   ///<param name="declareTypes">Declares the assemblies whose types the samples hold: Compze's own are declared for you.</param>
   ///<param name="specificationFile">Leave it out: the compiler gives the path of the calling source file.</param>
   static ISerializationSamples In(string folder, Func<TypeMapBuilder, TypeMapBuilder> declareTypes, [CallerFilePath] string specificationFile = "")
   {
      //wip: the design, put to Magnus on the topic f3036d785ce38427232745c11e2b23cd before it is built.
      throw new NotImplementedException();
   }

   ///<summary>Lists <paramref name="snapshot"/>, a snapshot of a <typeparamref name="TTaggregate"/>, as a memory image state store keeps it<br/>
   /// in the folder or the table of the class it calls <paramref name="storedAs"/>: the name that <c>TaggregateFilesBuilder.FolderOf</c><br/>
   /// or <c>TaggregateRowsBuilder.ClassNamed</c> gives the class.</summary>
   ///<remarks>The samples of a class are known by that name, as the store knows its files or rows by it: they are read as the snapshot type<br/>
   /// the class has when they are read, whatever its type had when they were written.</remarks>
   ISerializationSamples Snapshot<TTaggregate, TSnapshot>(string storedAs, TSnapshot snapshot)
      where TTaggregate : ISnapshotable<TTaggregate, TSnapshot>
      where TSnapshot : notnull;

   ///<summary>Lists <paramref name="wrappedTevent"/>, a tevent as the tevent store keeps it: wrapped as its taggregate publishes it, which<br/>
   /// <see cref="Compze.Teventive.Taggregates.BaseClasses.TaggregateIdentifyingTevent.WrapIn(Type, ITaggregateTeventWithIdentity)"/> does.</summary>
   ISerializationSamples Tevent(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent);

   ///<summary>Lists <paramref name="tessage"/> as an endpoint's inbox and outbox keep it.</summary>
   ISerializationSamples Tessage(IExactlyOnceTessage tessage);

   ///<summary>Lists <paramref name="document"/> as the document db keeps it.</summary>
   ISerializationSamples Document(object document);

   ///<summary>Asserts that every sample in the folder reads back with nothing lost. First keeps a new sample of each value listed whose<br/>
   /// shape no sample of its type has: the same members, nested the same way, holding values of the same types. It then fails, listing the<br/>
   /// new samples, so that they are committed with the change that made them.</summary>
   ///<remarks>A sample reads back when its type is still known, by its type id or, for a snapshot, by its class's name; when it reads as<br/>
   /// the store would read it, refusing a member the type no longer has; and when what was read, written again, holds every member the<br/>
   /// sample holds with a value, with an equal value. Member order, formatting, members the sample doesn't hold or holds as null, members<br/>
   /// only today's build writes and members the type names as removed with<br/>
   /// <see cref="Compze.Abstractions.Serialization.RemovedMembersAttribute"/> make no difference.</remarks>
   ///<remarks>A sample is never written over: one that no longer reads back is fixed in the code, or deleted on purpose.</remarks>
   void AssertEachReadsBack();
}
