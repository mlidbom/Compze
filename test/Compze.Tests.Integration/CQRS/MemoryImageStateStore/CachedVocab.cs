using Compze.Teventive.TaggregateStores;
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
   public CachedVocab(TaggregateDependencies dependencies) : base(dependencies) {}

   static readonly TeventRouting<CachedVocab, ICachedVocabTevent> Appliers = DeclareAppliers(it => it
     .For<ICachedVocabTevent.ICreated>(static (vocab, tevent) =>
      {
         vocab.Question = tevent.Question;
         vocab.SynonymOf = tevent.SynonymOf;
      })
     .For<ICachedVocabTevent.IMeaningChanged>(static (vocab, tevent) => vocab.Meaning = tevent.Meaning)
     .For<ICachedVocabTevent.IQuestionChanged>(static (vocab, tevent) => vocab.Question = tevent.Question)
     .For<ICachedVocabTevent.IDeleted>(static (_, _) => {}));

   protected override TeventRouting TeventAppliers => Appliers;

   public string Question { get; private set; } = "";
   public string Meaning { get; private set; } = "";

   ///<summary>The vocab whose meaning this one shares, if any.</summary>
   public EntityId? SynonymOf { get; private set; }

   public static CachedVocab Create(ITaggregateStoreUpdater taggregates, EntityId id, string question, string meaning, EntityId? synonymOf = null)
   {
      var vocab = taggregates.Create<CachedVocab>();
      vocab.Publish(new CachedVocabCreated(id, question, synonymOf));
      vocab.ChangeMeaning(meaning);
      return vocab;
   }

   public void ChangeMeaning(string meaning) => Publish(new CachedVocabMeaningChanged(meaning));

   public void ChangeQuestion(string question) => Publish(new CachedVocabQuestionChanged(question));

   public void Delete() => Publish(new CachedVocabDeleted());

   public CachedVocabSnapshot TakeSnapshot() => new() { Id = Id, Question = Question, Meaning = Meaning, SynonymOf = SynonymOf };

   public void RestoreFrom(CachedVocabSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Question = snapshot.Question;
      Meaning = snapshot.Meaning;
      SynonymOf = snapshot.SynonymOf;
   }
}

///<summary>A <see cref="CachedVocab"/>'s whole state, as its JSON file or row and the MemoryPack cache hold it. Its <see cref="EntityId"/>s are<br/>
/// marked <see cref="MemoryPackAllowSerializeAttribute"/>, as a consumer marks them, for the cache to write them.</summary>
[MemoryPackable]
partial class CachedVocabSnapshot
{
   [MemoryPackAllowSerialize] public EntityId Id { get; init; } = null!;
   public string Question { get; init; } = "";
   public string Meaning { get; init; } = "";
   [MemoryPackAllowSerialize] public EntityId? SynonymOf { get; init; }

   ///<summary>Tells <see cref="VocabSnapshotsReadFromJson"/> that the store's serializer has read this snapshot from its JSON: MemoryPack, which<br/>
   /// reads it from a load cache, calls no such method.</summary>
   [OnDeserialized] void TellTheWatch(StreamingContext _) => VocabSnapshotsReadFromJson.Read(Id.Value);
}

///<summary>The same vocab note, as a later version of the program keeps it: its snapshot has one field more, so a cache written for<br/>
/// <see cref="CachedVocabSnapshot"/> doesn't fit it, while the JSON files still do.</summary>
class CachedVocabWithTags : Taggregate<CachedVocabWithTags, ICachedVocabTevent, CachedVocabTevent, ICachedVocabTevent<ICachedVocabTevent>, CachedVocabTevent<CachedVocabTevent>>,
                            ISnapshotable<CachedVocabWithTags, CachedVocabWithTagsSnapshot>
{
   public CachedVocabWithTags(TaggregateDependencies dependencies) : base(dependencies) {}

   static readonly TeventRouting<CachedVocabWithTags, ICachedVocabTevent> Appliers = DeclareAppliers(it => it
     .For<ICachedVocabTevent.ICreated>(static (vocab, tevent) =>
      {
         vocab.Question = tevent.Question;
         vocab.SynonymOf = tevent.SynonymOf;
      })
     .For<ICachedVocabTevent.IMeaningChanged>(static (vocab, tevent) => vocab.Meaning = tevent.Meaning)
     .For<ICachedVocabTevent.IDeleted>(static (_, _) => {}));

   protected override TeventRouting TeventAppliers => Appliers;

   string Question { get; set; } = "";
   public string Meaning { get; private set; } = "";
   EntityId? SynonymOf { get; set; }
   IReadOnlyList<string> Tags { get; set; } = [];

   public CachedVocabWithTagsSnapshot TakeSnapshot() => new() { Id = Id, Question = Question, Meaning = Meaning, SynonymOf = SynonymOf, Tags = [..Tags] };

   public void RestoreFrom(CachedVocabWithTagsSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      Question = snapshot.Question;
      Meaning = snapshot.Meaning;
      SynonymOf = snapshot.SynonymOf;
      Tags = snapshot.Tags;
   }
}

///<summary>A <see cref="CachedVocabWithTags"/>'s whole state: a <see cref="CachedVocabSnapshot"/> with tags.</summary>
[MemoryPackable]
partial class CachedVocabWithTagsSnapshot
{
   [MemoryPackAllowSerialize] public EntityId Id { get; init; } = null!;
   public string Question { get; init; } = "";
   public string Meaning { get; init; } = "";
   [MemoryPackAllowSerialize] public EntityId? SynonymOf { get; init; }
   public List<string> Tags { get; init; } = [];
}

interface ICachedVocabTevent<out T> : ITaggregateTevent<T> where T : ICachedVocabTevent;
interface ICachedVocabTevent : ITaggregateTevent
{
   interface ICreated : ICachedVocabTevent, ITaggregateCreatedTevent
   {
      string Question { get; }
      EntityId? SynonymOf { get; }
   }

   interface IMeaningChanged : ICachedVocabTevent
   {
      string Meaning { get; }
   }

   interface IQuestionChanged : ICachedVocabTevent
   {
      string Question { get; }
   }

   interface IDeleted : ICachedVocabTevent, ITaggregateDeletedTevent;
}

[UsedImplicitly] //Built by reflection, around each tevent the taggregate publishes.
class CachedVocabTevent<T>(T tevent) : TaggregateTevent<T>(tevent), ICachedVocabTevent<T> where T : ICachedVocabTevent;
abstract class CachedVocabTevent : TaggregateTevent, ICachedVocabTevent
{
   protected CachedVocabTevent() {}
   protected CachedVocabTevent(EntityId taggregateId) : base(taggregateId) {}
}

class CachedVocabCreated(EntityId id, string question, EntityId? synonymOf = null) : CachedVocabTevent(id), ICachedVocabTevent.ICreated
{
   public string Question { get; private set; } = question;
   public EntityId? SynonymOf { get; private set; } = synonymOf;
}

class CachedVocabMeaningChanged(string meaning) : CachedVocabTevent, ICachedVocabTevent.IMeaningChanged
{
   public string Meaning { get; private set; } = meaning;
}

class CachedVocabQuestionChanged(string question) : CachedVocabTevent, ICachedVocabTevent.IQuestionChanged
{
   public string Question { get; private set; } = question;
}

class CachedVocabDeleted : CachedVocabTevent, ICachedVocabTevent.IDeleted;
