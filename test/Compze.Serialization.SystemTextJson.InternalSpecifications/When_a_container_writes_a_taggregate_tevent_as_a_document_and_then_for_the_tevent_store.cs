using Compze.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using static Compze.Serialization.SystemTextJson.InternalSpecifications.TeventStoreTeventSerializerTests;

namespace Compze.Serialization.SystemTextJson.InternalSpecifications;

///<summary>The tevent store's serializer has a rule of its own, which leaves out what <see cref="Teventive.Taggregates.Tevents.TaggregateTevent"/><br/>
/// declares, as the tevent store keeps it in columns of its own. A container's other serializers write it, though they write with options<br/>
/// built for the same type map: written as a document first, the tevent is then written for the tevent store.</summary>
public class When_a_container_writes_a_taggregate_tevent_as_a_document_and_then_for_the_tevent_store : SerializerTest
{
   readonly string _asADocument;
   readonly string _forTheTeventStore;

   public When_a_container_writes_a_taggregate_tevent_as_a_document_and_then_for_the_tevent_store()
   {
      var tevent = new TestTevent("Test1", "Test2", taggregateVersion: 2, taggregateId: EntityId.New(), utcTimeStamp: DateTimeOffset.UtcNow);
      _asADocument = DocumentSerializer.Serialize(tevent);
      _forTheTeventStore = TeventSerializer.Serialize(new TaggregateTevent<TestTevent>(tevent));
   }

   [XF] public void the_document_holds_the_taggregate_version() => _asADocument.Must().Contain("\"TaggregateVersion\": 2");

   [XF] public void what_is_written_for_the_tevent_store_leaves_it_out() => _forTheTeventStore.Must().Satisfy(it => !it.Contains("TaggregateVersion", StringComparison.Ordinal));
}
