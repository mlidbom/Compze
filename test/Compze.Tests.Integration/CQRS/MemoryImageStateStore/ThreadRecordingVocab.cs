using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A vocab note, much reduced, whose restore reports to <see cref="RecordedThreads"/>, a service of the container, the thread it runs on:<br/>
/// for specifications of the threads a memory image state store loads on. Its snapshot is a <see cref="CachedVocabSnapshot"/>, which<br/>
/// MemoryPack serializes, so a store with its storage in files may start from a MemoryPack cache of it.</summary>
class ThreadRecordingVocab : Taggregate<ThreadRecordingVocab, ICachedVocabTevent, CachedVocabTevent, ICachedVocabTevent<ICachedVocabTevent>, CachedVocabTevent<CachedVocabTevent>>,
                             ISnapshotable<ThreadRecordingVocab, CachedVocabSnapshot>
{
   static readonly TeventRouting<ThreadRecordingVocab, ICachedVocabTevent> Appliers = DeclareAppliers(it => it
     .For<ICachedVocabTevent.ICreated>(static (vocab, tevent) => vocab.Question = tevent.Question)
     .For<ICachedVocabTevent.IMeaningChanged>(static (vocab, tevent) => vocab.Meaning = tevent.Meaning)
     .For<ICachedVocabTevent.IDeleted>(static (_, _) => {}));

   protected override TeventRouting TeventAppliers => Appliers;

   readonly RecordedThreads _restoringThreads;

   internal ThreadRecordingVocab(TaggregateDependencies dependencies, RecordedThreads restoringThreads) : base(dependencies) => _restoringThreads = restoringThreads;

   string Question { get; set; } = "";
   public string Meaning { get; private set; } = "";

   public static ThreadRecordingVocab Create(ITaggregateStoreUpdater taggregates, EntityId id, string question, string meaning)
   {
      var vocab = taggregates.Create<ThreadRecordingVocab>();
      vocab.Publish(new CachedVocabCreated(id, question));
      vocab.Publish(new CachedVocabMeaningChanged(meaning));
      return vocab;
   }

   public CachedVocabSnapshot TakeSnapshot() => new() { Id = Id, Question = Question, Meaning = Meaning };

   public void RestoreFrom(CachedVocabSnapshot snapshot)
   {
      _restoringThreads.Record();
      RestoreIdentity(snapshot.Id);
      Question = snapshot.Question;
      Meaning = snapshot.Meaning;
   }
}
