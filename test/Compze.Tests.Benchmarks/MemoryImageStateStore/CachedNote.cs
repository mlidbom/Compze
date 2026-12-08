using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using MemoryPack;

namespace Compze.Tests.Benchmarks.MemoryImageStateStore;

///<summary>A note whose snapshot MemoryPack serializes, about 5,000 characters of JSON, as the tooling hub's taggregates average: for a memory<br/>
/// image state store that starts from a MemoryPack cache.</summary>
class CachedNote : Taggregate<CachedNote, ICachedNoteTevent, CachedNoteTevent, ICachedNoteTevent<ICachedNoteTevent>, CachedNoteTevent<CachedNoteTevent>>,
                   ISnapshotable<CachedNote, CachedNoteSnapshot>
{
   const int SentencesPerNote = 18;

   static readonly TeventRouting<CachedNote, ICachedNoteTevent> Appliers = DeclareAppliers(it => it
     .For<ICachedNoteTevent.ICreated>(static (note, created) =>
      {
         note._question = created.Question;
         note._answer = created.Answer;
         note._sentences = created.Sentences;
      })
     .For<ICachedNoteTevent.IAnswerChanged>(static (note, changed) => note._answer = changed.Answer));

   protected override TeventRouting TeventAppliers => Appliers;

   string _question = "";
   string _answer = "";
   List<CachedNoteSentence> _sentences = [];

   CachedNote(TaggregateDependencies dependencies) : base(dependencies) {}

   ///<summary>The note numbered <paramref name="noteIndex"/>, with text of its own.</summary>
   public static CachedNote Numbered(ITaggregateStoreUpdater taggregates, int noteIndex)
   {
      var note = taggregates.Create<CachedNote>();
      note.Publish(new CachedNoteTevent.Created(EntityId.New(),
                                                $"What does sentence group {noteIndex} say about the memory image state store's start?",
                                                $"The answer to note {noteIndex}.",
                                                [..Enumerable.Range(0, SentencesPerNote).Select(position => CachedNoteSentence.Numbered(noteIndex, position))]));
      return note;
   }

   public static CachedNote Empty(TaggregateDependencies dependencies) => new(dependencies);

   public void ChangeAnswer(string answer) => Publish(new CachedNoteTevent.AnswerChanged(answer));

   public CachedNoteSnapshot TakeSnapshot() => new() { Id = Id.Value, Question = _question, Answer = _answer, Sentences = _sentences };

   public void RestoreFrom(CachedNoteSnapshot snapshot)
   {
      RestoreIdentity(new EntityId(snapshot.Id));
      _question = snapshot.Question;
      _answer = snapshot.Answer;
      _sentences = snapshot.Sentences;
   }
}

///<summary>A <see cref="CachedNote"/>'s whole state, as its row and the MemoryPack cache hold it.</summary>
[MemoryPackable]
partial class CachedNoteSnapshot
{
   public Guid Id { get; init; }
   public string Question { get; init; } = "";
   public string Answer { get; init; } = "";
   public List<CachedNoteSentence> Sentences { get; init; } = [];
}

///<summary>One of a <see cref="CachedNote"/>'s sentences, about 300 characters of JSON.</summary>
[MemoryPackable]
partial class CachedNoteSentence
{
   public string Text { get; init; } = "";
   public string Translation { get; init; } = "";
   public int Position { get; init; }

   internal static CachedNoteSentence Numbered(int noteIndex, int position) =>
      new()
      {
         Text = $"Sentence {position} of note {noteIndex}: a memory image loads every taggregate at its start, so how fast it starts grows with what it holds.",
         Translation = $"Translation {position} of note {noteIndex}: what the sentence says, in another language.",
         Position = position
      };
}

interface ICachedNoteTevent : ITaggregateTeventWithIdentity
{
   interface ICreated : ICachedNoteTevent, ITaggregateCreatedTevent
   {
      string Question { get; }
      string Answer { get; }
      List<CachedNoteSentence> Sentences { get; }
   }

   interface IAnswerChanged : ICachedNoteTevent
   {
      string Answer { get; }
   }
}

interface ICachedNoteTevent<out T> : ITaggregateTevent<T> where T : ICachedNoteTevent;

abstract class CachedNoteTevent : TaggregateTeventWithIdentity, ICachedNoteTevent
{
   protected CachedNoteTevent() {}
   CachedNoteTevent(EntityId noteId) : base(noteId) {}

   internal class Created(EntityId noteId, string question, string answer, List<CachedNoteSentence> sentences) : CachedNoteTevent(noteId), ICachedNoteTevent.ICreated
   {
      public string Question { get; } = question;
      public string Answer { get; } = answer;
      public List<CachedNoteSentence> Sentences { get; } = sentences;
   }

   internal class AnswerChanged(string answer) : CachedNoteTevent, ICachedNoteTevent.IAnswerChanged
   {
      public string Answer { get; } = answer;
   }
}

#pragma warning disable CA1812 // Instantiated via reflection: the taggregate wraps each tevent it publishes in it, closed over the tevent's type.
class CachedNoteTevent<T>(T tevent) : TaggregateTevent<T>(tevent), ICachedNoteTevent<T> where T : ICachedNoteTevent;
