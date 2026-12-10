using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A note with tags: a taggregate whose snapshot holds an <see cref="ImmutableValueEqualityList{T}"/> declared as the type itself, as a<br/>
/// consumer declares one, and, to show that the serializer loses nothing even so, one declared as an <see cref="IReadOnlyList{T}"/>, which<br/>
/// hides its equality.</summary>
class StoredTaggedNote : Taggregate<StoredTaggedNote, IStoredTaggedNoteTevent, StoredTaggedNoteTevent, IStoredTaggedNoteTevent<IStoredTaggedNoteTevent>, StoredTaggedNoteTevent<StoredTaggedNoteTevent>>,
                         ISnapshotable<StoredTaggedNote, StoredTaggedNoteSnapshot>
{
   public StoredTaggedNote(TaggregateDependencies dependencies) : base(dependencies) {}

   static readonly TeventRouting<StoredTaggedNote, IStoredTaggedNoteTevent> Appliers = DeclareAppliers(it => it
     .For<IStoredTaggedNoteTevent.ICreated>(static (note, tevent) =>
      {
         note.Tags = tevent.Tags;
         note.TagsDeclaredAsAReadOnlyList = tevent.Tags;
      }));

   protected override TeventRouting TeventAppliers => Appliers;

   public ImmutableValueEqualityList<string> Tags { get; private set; } = [];

   public IReadOnlyList<string> TagsDeclaredAsAReadOnlyList { get; private set; } = [];

   public static StoredTaggedNote Create(ITaggregateStoreUpdater taggregates, EntityId id, ImmutableValueEqualityList<string> tags)
   {
      var note = taggregates.Create<StoredTaggedNote>();
      note.Publish(new StoredTaggedNoteCreated(id, tags));
      return note;
   }

   public StoredTaggedNoteSnapshot TakeSnapshot() => new(Id, Tags, TagsDeclaredAsAReadOnlyList);

   public void RestoreFrom(StoredTaggedNoteSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Tags = snapshot.Tags;
      TagsDeclaredAsAReadOnlyList = snapshot.TagsDeclaredAsAReadOnlyList;
   }
}

class StoredTaggedNoteSnapshot(EntityId id, ImmutableValueEqualityList<string> tags, IReadOnlyList<string> tagsDeclaredAsAReadOnlyList)
{
   public EntityId Id { get; } = id;
   public ImmutableValueEqualityList<string> Tags { get; } = tags;
   public IReadOnlyList<string> TagsDeclaredAsAReadOnlyList { get; } = tagsDeclaredAsAReadOnlyList;
}

interface IStoredTaggedNoteTevent<out T> : ITaggregateTevent<T> where T : IStoredTaggedNoteTevent;
interface IStoredTaggedNoteTevent : ITaggregateTevent
{
   interface ICreated : IStoredTaggedNoteTevent, ITaggregateCreatedTevent
   {
      ImmutableValueEqualityList<string> Tags { get; }
   }
}

[UsedImplicitly] //Built by reflection, around each tevent the taggregate publishes.
class StoredTaggedNoteTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IStoredTaggedNoteTevent<T> where T : IStoredTaggedNoteTevent;
abstract class StoredTaggedNoteTevent : TaggregateTevent, IStoredTaggedNoteTevent
{
   protected StoredTaggedNoteTevent(EntityId taggregateId) : base(taggregateId) {}
}

class StoredTaggedNoteCreated(EntityId id, ImmutableValueEqualityList<string> tags) : StoredTaggedNoteTevent(id), IStoredTaggedNoteTevent.ICreated
{
   public ImmutableValueEqualityList<string> Tags { get; private set; } = tags;
}
