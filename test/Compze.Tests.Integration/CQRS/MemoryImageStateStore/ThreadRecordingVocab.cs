using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A vocab note, much reduced, whose restore tells <see cref="RestoringThreads"/>, a service of the container, the thread it runs on:<br/>
/// for specifications of the threads a memory image state store loads on. Its snapshot is a <see cref="CachedVocabSnapshot"/>, which<br/>
/// MemoryPack serializes, so a store kept in files may start from a MemoryPack cache of it.</summary>
class ThreadRecordingVocab : Taggregate<ThreadRecordingVocab, ICachedVocabTevent, CachedVocabTevent, ICachedVocabTevent<ICachedVocabTevent>, CachedVocabTevent<CachedVocabTevent>>,
                             ISnapshotable<ThreadRecordingVocab, CachedVocabSnapshot>
{
   static readonly TeventRouting<ThreadRecordingVocab, ICachedVocabTevent> Appliers = DeclareAppliers(it => it
     .For<ICachedVocabCreated>(static (vocab, tevent) => vocab.Question = tevent.Question)
     .For<ICachedVocabMeaningChanged>(static (vocab, tevent) => vocab.Meaning = tevent.Meaning)
     .For<ICachedVocabDeleted>(static (_, _) => {}));

   protected override TeventRouting TeventAppliers => Appliers;

   readonly RestoringThreads _restoringThreads;

   internal ThreadRecordingVocab(RestoringThreads restoringThreads) => _restoringThreads = restoringThreads;

   string Question { get; set; } = "";
   public string Meaning { get; private set; } = "";

   public static ThreadRecordingVocab Create(RestoringThreads restoringThreads, EntityId id, string question, string meaning)
   {
      var vocab = new ThreadRecordingVocab(restoringThreads);
      vocab.Publish(new CachedVocabCreated(id, question));
      vocab.Publish(new CachedVocabMeaningChanged(meaning));
      return vocab;
   }

   public CachedVocabSnapshot TakeSnapshot() => new() { Id = Id.Value, Question = Question, Meaning = Meaning };

   public void RestoreFrom(CachedVocabSnapshot snapshot)
   {
      _restoringThreads.Restoring();
      RestoreIdentity(new EntityId(snapshot.Id));
      Question = snapshot.Question;
      Meaning = snapshot.Meaning;
   }
}
