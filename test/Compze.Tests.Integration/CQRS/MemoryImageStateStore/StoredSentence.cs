using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A sentence note, much reduced: a second taggregate class, for a unit of work that holds one class and looks up another.</summary>
class StoredSentence : Taggregate<StoredSentence, IStoredSentenceTevent, StoredSentenceTevent, IStoredSentenceTevent<IStoredSentenceTevent>, StoredSentenceTevent<StoredSentenceTevent>>,
                       ISnapshotable<StoredSentence, StoredSentenceSnapshot>,
                       IStoredNote
{
   public StoredSentence(TaggregateDependencies dependencies) : base(dependencies) {}

   static readonly TeventRouting<StoredSentence, IStoredSentenceTevent> Appliers = DeclareAppliers(it => it
     .For<IStoredSentenceTevent.ICreated>(static (sentence, tevent) => sentence.Text = tevent.Text));

   protected override TeventRouting TeventAppliers => Appliers;

   string Text { get; set; } = "";

   public static StoredSentence Create(ITaggregateStoreUpdater taggregates, EntityId id, string text)
   {
      var sentence = taggregates.Create<StoredSentence>();
      sentence.Publish(new StoredSentenceCreated(id, text));
      return sentence;
   }

   public StoredSentenceSnapshot TakeSnapshot() => new(Id, Text);

   public void RestoreFrom(StoredSentenceSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Text = snapshot.Text;
   }
}

class StoredSentenceSnapshot(EntityId id, string text)
{
   public EntityId Id { get; } = id;
   public string Text { get; } = text;
}

interface IStoredSentenceTevent<out T> : ITaggregateTevent<T> where T : IStoredSentenceTevent;
interface IStoredSentenceTevent : ITaggregateTevent
{
   interface ICreated : IStoredSentenceTevent, ITaggregateCreatedTevent
   {
      string Text { get; }
   }
}

[UsedImplicitly] //Built by reflection, around each tevent the taggregate publishes.
class StoredSentenceTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IStoredSentenceTevent<T> where T : IStoredSentenceTevent;
abstract class StoredSentenceTevent : TaggregateTevent, IStoredSentenceTevent
{
   protected StoredSentenceTevent(EntityId taggregateId) : base(taggregateId) {}
}

class StoredSentenceCreated(EntityId id, string text) : StoredSentenceTevent(id), IStoredSentenceTevent.ICreated
{
   public string Text { get; private set; } = text;
}
