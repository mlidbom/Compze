using System.Text;
using System.Text.Json.Nodes;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.Testing;
using Compze.Hosting.Testing.Wiring;
using Compze.Must;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public class Given_the_json_file_of_a_stored_vocab : UniversalTestBase
{
   readonly DirectoryInfo _folder = new(Path.Combine(Path.GetTempPath(), "compze-vocab-file-text", Guid.NewGuid().ToString("N")));
   readonly IDependencyInjectionContainer _container;
   readonly StoredVocab _vocab = StoredVocab.Create(EntityId.New(), "食べる \"taberu\"\n🍚");
   readonly ITaggregateJsonFiles _files;
   readonly string _path;

   public Given_the_json_file_of_a_stored_vocab()
   {
      var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
      var registrar = PCTSerializerAttribute.Serializer switch
      {
         Serializer.Newtonsoft => builder.Registrar.NewtonsoftTaggregateSnapshotSerializer(),
         Serializer.SystemTextJson => builder.Registrar.SystemTextJsonTaggregateSnapshotSerializer(),
         _ => throw new ArgumentOutOfRangeException()
      };
      registrar.LocalTessagingEngine(_ => {})
               .MemoryImageStateStore(store => store.Taggregate(() => new StoredVocab())
                                                    .StoredInJsonFiles(_folder, files => files.FolderOf<StoredVocab>("vocab")));
      _container = builder.Build();
      _container.ScopeFactory.ExecuteUnitOfWork(scope => scope.Resolve<ITaggregateStoreUpdater>().Add(_vocab));
      _files = _container.RootResolver.Resolve<ITaggregateJsonFiles>();
      _path = _files.PathOf(_vocab);
   }

   [PCTSerializer] public void FileTextOf_encoded_as_UTF8_is_byte_for_byte_the_file_the_store_wrote() =>
      Encoding.UTF8.GetBytes(_files.FileTextOf(_vocab)).Must().SequenceEqual(File.ReadAllBytes(_path));

   [PCTSerializer] public void FileTextOf_uses_the_supplied_vocabs_state_even_when_the_file_holds_another_version() =>
      _files.FileTextOf(StoredVocab.Create(_vocab.Id, "nomu")).Must().Contain("nomu");

   [PCTSerializer] public void TaggregateFromFileText_refuses_an_unknown_member_naming_how_to_declare_it_removed() =>
      Invoking(() => _files.TaggregateFromFileText(typeof(StoredVocab), FileWithMember("Misspelled", "to eat").ToJsonString()))
        .Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Misspelled")]""");

   JsonObject FileWithMember(string member, string value)
   {
      var json = JsonNode.Parse(File.ReadAllText(_path))!.AsObject();
      json[member] = value;
      return json;
   }

   public sealed class when_reading_an_earlier_version_with_a_removed_member : Given_the_json_file_of_a_stored_vocab
   {
      readonly StoredVocab _fromText;
      readonly StoredVocab _fromTheStore;
      readonly StoredVocab _beforeReload;

      public when_reading_an_earlier_version_with_a_removed_member()
      {
         var earlier = FileWithMember("Reading", "たべる");
         earlier["Meaning"] = "to eat";
         File.WriteAllText(_path, earlier.ToJsonString(), Encoding.UTF8);
         var taggregateClass = _files.TaggregateWhoseFileIs(_path)!.Class;
         _fromText = (StoredVocab)_files.TaggregateFromFileText(taggregateClass, Encoding.UTF8.GetString(File.ReadAllBytes(_path)));
         var reader = _container.RootResolver.Resolve<ITaggregateStoreReader>();
         _beforeReload = reader.Get<StoredVocab>(_vocab.Id);
         _container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
         _fromTheStore = reader.Get<StoredVocab>(_vocab.Id);
      }

      [PCTSerializer] public void TaggregateFromFileText_restores_the_same_state_as_the_store_loads_from_the_file() =>
         _fromText.TakeSnapshot().Must().DeepEqual(_fromTheStore.TakeSnapshot());

      [PCTSerializer] public void TaggregateFromFileText_recovers_the_earlier_meaning() => _fromText.Meaning.Must().Be("to eat");

      [PCTSerializer] public void reading_the_text_leaves_the_stores_vocab_unchanged() => _beforeReload.Meaning.Must().Be("");
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _container.DisposeAsync();
      _folder.Delete(recursive: true);
   }
}
