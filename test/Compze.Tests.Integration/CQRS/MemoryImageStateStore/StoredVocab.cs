using Compze.Teventive.TaggregateStores;
using System.Runtime.Serialization;
using Compze.Abstractions;
using Compze.Internals.Serialization;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A vocab note, much reduced: a taggregate that a memory image state store persists as a snapshot.</summary>
class StoredVocab : Taggregate<StoredVocab, IStoredVocabTevent, StoredVocabTevent, IStoredVocabTevent<IStoredVocabTevent>, StoredVocabTevent<StoredVocabTevent>>,
                    ISnapshotable<StoredVocab, StoredVocabSnapshot>,
                    IStoredNote
{
   ///<summary>The vocab's routing, for a class derived from the vocab to extend.</summary>
   protected static readonly TeventRouting<StoredVocab, IStoredVocabTevent> Appliers = DeclareAppliers(it => it
     .For<IStoredVocabTevent.Created>(static (vocab, tevent) => vocab.Question = tevent.Question)
     .For<IStoredVocabTevent.QuestionChanged>(static (vocab, tevent) => vocab.Question = tevent.Question)
     .For<IStoredVocabTevent.MeaningChanged>(static (vocab, tevent) =>
      {
         if(tevent.Meaning == MeaningTriggeringApplierFailure) throw new InvalidOperationException("This meaning fails to apply.");
         vocab.Meaning = tevent.Meaning;
      })
     .For<IStoredVocabTevent.Deleted>(static (_, _) => {}));

   protected override TeventRouting TeventAppliers => Appliers;

   public const string MeaningTriggeringApplierFailure = "a meaning that fails to apply";

   public string Question { get; private set; } = "";
   public string Meaning { get; private set; } = "";

   ///<summary>The dictionary the container built this vocab with, if it built it: for the specifications of taggregates with dependencies.</summary>
   public VocabDictionary? Dictionary { get; }

   ///<summary>The readings the container built this vocab with, if it built it.</summary>
   public VocabReadings? Readings { get; }

   ///<summary>A vocab with nothing of the container in it, as the domain makes a new one.</summary>
   public StoredVocab(TaggregateDependencies dependencies) : base(dependencies) {}

   ///<summary>A vocab built with two services of the container, as a memory image state store declared with a registration builds one.</summary>
   public StoredVocab(TaggregateDependencies dependencies, VocabDictionary dictionary, VocabReadings readings) : base(dependencies)
   {
      Dictionary = dictionary;
      Readings = readings;
   }


   public static StoredVocab Create(ITaggregateStoreUpdater taggregates, EntityId id, string question)
   {
      var vocab = taggregates.Create<StoredVocab>();
      vocab.PublishCreated(id, question);
      return vocab;
   }

   ///<summary>Makes this new, empty instance the vocab <paramref name="id"/>.</summary>
   public void PublishCreated(EntityId id, string question) => Publish(new StoredVocabCreated(id, question));

   public void ChangeMeaning(string meaning) => Publish(new StoredVocabMeaningChanged(meaning));

   public void ChangeQuestion(string question) => Publish(new StoredVocabQuestionChanged(question));

   public void Delete() => Publish(new StoredVocabDeleted());

   public StoredVocabSnapshot TakeSnapshot() => new(Id, Question, Meaning);

   public void RestoreFrom(StoredVocabSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Question = snapshot.Question;
      Meaning = snapshot.Meaning;
   }
}

///<summary>A vocab's whole state, as a memory image state store persists it. It doesn't override Equals, which a reload doesn't need.</summary>
[RemovedMembers("Reading")]
class StoredVocabSnapshot(EntityId id, string question, string meaning)
{
   public EntityId Id { get; } = id;
   public string Question { get; } = question;
   public string Meaning { get; } = meaning;

   ///<summary>Notifies <see cref="VocabSnapshotSerializations"/> that the serializer writes this snapshot.</summary>
   [OnSerializing] void OnSerializing(StreamingContext _) => VocabSnapshotSerializations.RecordWrite(Id);
}

interface IStoredVocabTevent<out T> : ITaggregateTevent<T> where T : IStoredVocabTevent;
interface IStoredVocabTevent : ITaggregateTevent
{
   interface Created : IStoredVocabTevent, ITaggregateCreatedTevent
   {
      string Question { get; }
   }

   interface QuestionChanged : IStoredVocabTevent
   {
      string Question { get; }
   }

   interface MeaningChanged : IStoredVocabTevent
   {
      string Meaning { get; }
   }

   interface Deleted : IStoredVocabTevent, ITaggregateDeletedTevent;
}

[UsedImplicitly] //Built by reflection, around each tevent the taggregate publishes.
class StoredVocabTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IStoredVocabTevent<T> where T : IStoredVocabTevent;
abstract class StoredVocabTevent : TaggregateTevent, IStoredVocabTevent
{
   protected StoredVocabTevent() {}
   protected StoredVocabTevent(EntityId taggregateId) : base(taggregateId) {}
}

class StoredVocabCreated(EntityId id, string question) : StoredVocabTevent(id), IStoredVocabTevent.Created
{
   public string Question { get; private set; } = question;
}

class StoredVocabQuestionChanged(string question) : StoredVocabTevent, IStoredVocabTevent.QuestionChanged
{
   public string Question { get; private set; } = question;
}

class StoredVocabMeaningChanged(string meaning) : StoredVocabTevent, IStoredVocabTevent.MeaningChanged
{
   public string Meaning { get; private set; } = meaning;
}

class StoredVocabDeleted : StoredVocabTevent, IStoredVocabTevent.Deleted;
