using Compze.Abstractions;
using Compze.Serialization.SystemTextJson.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Tests.Integration.CQRS.MemoryImageStateStore;

namespace Compze.Tests.Integration.CQRS.SerializationSamples;

///<summary>A consumer's specification of its serialization samples: a value of each shape its stores keep, a snapshot of each taggregate<br/>
/// class, the tevents of its tevent store and the tessages of its inboxes and outboxes, read back from the samples earlier builds wrote.</summary>
public class What_earlier_builds_stored_reads_back
{
   public void Every_sample_reads_back_with_nothing_lost()
   {
      //wip: an [XF] fact once ISerializationSamples is built. Its design is with Magnus on the topic f3036d785ce38427232745c11e2b23cd.
      ISerializationSamples.In("SerializationSamples", types => types.MapTypesFromAssemblyContaining<AssemblyTypeMapper>())
                           .Snapshot<StoredVocab, StoredVocabSnapshot>("vocab", new StoredVocabSnapshot(EntityId.New(), question: "食べる", meaning: "to eat"))
                           .Tevent(TaggregateIdentifyingTevent.WrapIn(typeof(UserTevent<>), new UserRegistered(EntityId.New(), email: "someone@example.com", password: "secret")))
                           .Tessage(new RenameVocab(EntityId.New(), question: "飲む"))
                           .AssertEachReadsBack();
   }

   ///<summary>A tommand an exactly-once endpoint keeps in its outbox until it is delivered, and in its inbox until it is handled.</summary>
   class RenameVocab(EntityId vocab, string question) : Remotable.ExactlyOnce.Tommand
   {
      public EntityId Vocab { get; private set; } = vocab;
      public string Question { get; private set; } = question;
   }
}
