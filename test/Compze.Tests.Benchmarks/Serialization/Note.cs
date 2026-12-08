using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>A note shaped like JAStudio's: a question, an answer, sentences, flags, and conditions declared as an interface.</summary>
class Note : Taggregate<Note, INoteTevent, NoteTevent, INoteTevent<INoteTevent>, NoteTevent<NoteTevent>>,
             ISnapshotable<Note, NoteSnapshot>
{
   static readonly TeventRouting<Note, INoteTevent> Appliers = DeclareAppliers(it => it
     .For<INoteTevent.ICreated>(static (note, created) => note._content = created.Content));

   protected override TeventRouting TeventAppliers => Appliers;

   NoteContent _content = null!;

   Note(TaggregateDependencies dependencies) : base(dependencies) {}

   public static Note Create(ITaggregateStoreUpdater taggregates, NoteContent content)
   {
      var note = taggregates.Create<Note>();
      note.Publish(new NoteTevent.Created(EntityId.New(), content));
      return note;
   }

   public static Note Empty(TaggregateDependencies dependencies) => new(dependencies);

   public NoteContent Content => _content;

   public NoteSnapshot TakeSnapshot() => new(Id, _content);

   public void RestoreFrom(NoteSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      _content = snapshot.Content;
   }
}
