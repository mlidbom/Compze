using System.Runtime.Serialization;
using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;
using MemoryPack;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;
#pragma warning disable CA1812 //Uninstantiated class (used via reflection)

///<summary>A vocab note, much reduced, whose snapshot MemoryPack serializes: for a memory image state store that starts from a MemoryPack<br/>
/// cache, kept in files or tables.</summary>
class CachedVocab : Taggregate<CachedVocab, ICachedVocabTevent, CachedVocabTevent, ICachedVocabTevent<ICachedVocabTevent>, CachedVocabTevent<CachedVocabTevent>>,
                    ISnapshotable<CachedVocab, CachedVocabSnapshot>
{
   static readonly TeventRouting<CachedVocab, ICachedVocabTevent> Appliers = DeclareAppliers(it => it
     .For<ICachedVocabCreated>(static (vocab, tevent) => vocab.Question = tevent.Question)
     .For<ICachedVocabMeaningChanged>(static (vocab, tevent) => vocab.Meaning = tevent.Meaning)
     .For<ICachedVocabQuestionChanged>(static (vocab, tevent) => vocab.Question = tevent.Question)
     .For<ICachedVocabDeleted>(static (_, _) => {}));

   protected override TeventRouting TeventAppliers => Appliers;

   public string Question { get; private set; } = "";
   public string Meaning { get; private set; } = "";

   public static CachedVocab Create(EntityId id, string question, string meaning)
   {
      var vocab = new CachedVocab();
      vocab.Publish(new CachedVocabCreated(id, question));
      vocab.ChangeMeaning(meaning);
      return vocab;
   }

   public void ChangeMeaning(string meaning) => Publish(new CachedVocabMeaningChanged(meaning));

   public void ChangeQuestion(string question) => Publish(new CachedVocabQuestionChanged(question));

   public void Delete() => Publish(new CachedVocabDeleted());

   public CachedVocabSnapshot TakeSnapshot() => new() { Id = Id.Value, Question = Question, Meaning = Meaning };

   public void RestoreFrom(CachedVocabSnapshot snapshot)
   {
      RestoreIdentity(new EntityId(snapshot.Id));
      Question = snapshot.Question;
      Meaning = snapshot.Meaning;
   }
}

///<summary>A <see cref="CachedVocab"/>'s whole state, as its JSON file or row and the MemoryPack cache hold it.</summary>
[MemoryPackable]
partial class CachedVocabSnapshot
{
   public Guid Id { get; init; }
   public string Question { get; init; } = "";
   public string Meaning { get; init; } = "";

   ///<summary>Tells <see cref="VocabSnapshotsReadFromJson"/> that the store's serializer has read this snapshot from its JSON: MemoryPack, which<br/>
   /// reads it from a load cache, calls no such method.</summary>
   [OnDeserialized] void TellTheWatch(StreamingContext _) => VocabSnapshotsReadFromJson.Read(Id);
}

///<summary>The same vocab note, as a later version of the program keeps it: its snapshot has one field more, so a cache written for<br/>
/// <see cref="CachedVocabSnapshot"/> doesn't fit it, while the JSON files still do.</summary>
class CachedVocabWithTags : Taggregate<CachedVocabWithTags, ICachedVocabTevent, CachedVocabTevent, ICachedVocabTevent<ICachedVocabTevent>, CachedVocabTevent<CachedVocabTevent>>,
                            ISnapshotable<CachedVocabWithTags, CachedVocabWithTagsSnapshot>
{
   static readonly TeventRouting<CachedVocabWithTags, ICachedVocabTevent> Appliers = DeclareAppliers(it => it
     .For<ICachedVocabCreated>(static (vocab, tevent) => vocab.Question = tevent.Question)
     .For<ICachedVocabMeaningChanged>(static (vocab, tevent) => vocab.Meaning = tevent.Meaning)
     .For<ICachedVocabDeleted>(static (_, _) => {}));

   protected override TeventRouting TeventAppliers => Appliers;

   string Question { get; set; } = "";
   public string Meaning { get; private set; } = "";
   IReadOnlyList<string> Tags { get; set; } = [];

   public CachedVocabWithTagsSnapshot TakeSnapshot() => new() { Id = Id.Value, Question = Question, Meaning = Meaning, Tags = [..Tags] };

   public void RestoreFrom(CachedVocabWithTagsSnapshot snapshot)
   {
      RestoreIdentity(new EntityId(snapshot.Id));
      Question = snapshot.Question;
      Meaning = snapshot.Meaning;
      Tags = snapshot.Tags;
   }
}

///<summary>A <see cref="CachedVocabWithTags"/>'s whole state: a <see cref="CachedVocabSnapshot"/> with tags.</summary>
[MemoryPackable]
partial class CachedVocabWithTagsSnapshot
{
   public Guid Id { get; init; }
   public string Question { get; init; } = "";
   public string Meaning { get; init; } = "";
   public List<string> Tags { get; init; } = [];
}

interface ICachedVocabTevent<out T> : ITaggregateTevent<T> where T : ICachedVocabTevent;
interface ICachedVocabTevent : ITaggregateTevent;

[UsedImplicitly] //Built by reflection, around each tevent the taggregate publishes.
class CachedVocabTevent<T>(T tevent) : TaggregateTevent<T>(tevent), ICachedVocabTevent<T> where T : ICachedVocabTevent;
abstract class CachedVocabTevent : TaggregateTevent, ICachedVocabTevent
{
   protected CachedVocabTevent() {}
   protected CachedVocabTevent(EntityId taggregateId) : base(taggregateId) {}
}

interface ICachedVocabCreated : ICachedVocabTevent, ITaggregateCreatedTevent
{
   string Question { get; }
}

class CachedVocabCreated(EntityId id, string question) : CachedVocabTevent(id), ICachedVocabCreated
{
   public string Question { get; private set; } = question;
}

interface ICachedVocabMeaningChanged : ICachedVocabTevent
{
   string Meaning { get; }
}

class CachedVocabMeaningChanged(string meaning) : CachedVocabTevent, ICachedVocabMeaningChanged
{
   public string Meaning { get; private set; } = meaning;
}

interface ICachedVocabQuestionChanged : ICachedVocabTevent
{
   string Question { get; }
}

class CachedVocabQuestionChanged(string question) : CachedVocabTevent, ICachedVocabQuestionChanged
{
   public string Question { get; private set; } = question;
}

interface ICachedVocabDeleted : ICachedVocabTevent, ITaggregateDeletedTevent;

class CachedVocabDeleted : CachedVocabTevent, ICachedVocabDeleted;
