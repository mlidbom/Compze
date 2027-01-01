using System.Text;
using System.Text.Json.Nodes;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.xUnitBDD;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

public class Given_the_json_file_of_a_stored_vocab : UniversalTestBase
{
   readonly DirectoryInfo _folder = TestProcessDirectory.GetUnusedSubdirectoryPath("compze-vocab-file-text");
   readonly IDependencyInjectionContainer _container;
   readonly StoredVocab _vocab;
   readonly ITaggregateJsonFiles _files;
   readonly string _path;

   public Given_the_json_file_of_a_stored_vocab()
   {
      var builder = DIContainer.Microsoft.CreateTestingContainerBuilder();
      builder.Registrar.LocalTessagingEngine(_ => {})
               .MemoryImageStateStore(store => store.StoreInJsonFiles(_folder, files => files.Taggregate(dependencies => new StoredVocab(dependencies), folder: "vocab")));
      _container = builder.Build();
      _vocab = _container.ScopeFactory.ExecuteUnitOfWork(scope => StoredVocab.Create(scope.Resolve<ITaggregateStoreUpdater>(), EntityId.New(), "食べる \"taberu\"\n🍚"));
      _files = _container.RootResolver.Resolve<ITaggregateJsonFiles>();
      _path = _files.GetPath(_vocab);
   }

   [XF] public void GetFileText_encoded_as_UTF8_is_byte_for_byte_the_file_the_store_wrote() =>
      Encoding.UTF8.GetBytes(_files.GetFileText(_vocab)).Must().SequenceEqual(File.ReadAllBytes(_path));

   [XF] public void GetFileText_uses_the_supplied_vocabs_state_even_when_the_file_holds_another_version() =>
      _files.GetFileText(CreateUnstoredVocab(_vocab.Id, "nomu")).Must().Contain("nomu");

   [XF] public void GetFileText_holds_the_supplied_vocabs_version()
   {
      var vocab = CreateUnstoredVocab(EntityId.New(), "nomu");
      vocab.ChangeMeaning("to drink");
      _files.GetFileText(vocab).Must().Be(TaggregateFileTexts.GetExpectedFileText(vocab.TakeSnapshot(), version: 2));
   }

   [XF] public void DeserializeTaggregate_restores_the_version_the_text_holds() =>
      _files.DeserializeTaggregate(typeof(StoredVocab), TaggregateFileTexts.GetExpectedFileText(_vocab.TakeSnapshot(), version: 7)).Version.Must().Be(7);

   [XF] public void DeserializeTaggregate_restores_a_vocab_whose_text_holds_no_version_at_version_1() =>
      _files.DeserializeTaggregate(typeof(StoredVocab), TaggregateFileTexts.GetFileTextWithoutVersion(_vocab.TakeSnapshot())).Version.Must().Be(1);

   [XF] public void DeserializeTaggregate_rejects_an_unknown_member_naming_how_to_declare_it_removed() =>
      Invoking(() => _files.DeserializeTaggregate(typeof(StoredVocab), CreateFileWithMember("Misspelled", "to eat").ToJsonString()))
        .Must().Throw<Exception>().Which.Message.Must().Contain("""[RemovedMembers("Misspelled")]""");

   StoredVocab CreateUnstoredVocab(EntityId id, string question)
   {
      var vocab = _container.RootResolver.Resolve<ITaggregateInstantiator>().Create<StoredVocab>();
      vocab.PublishCreated(id, question);
      return vocab;
   }

   JsonObject CreateFileWithMember(string member, string value)
   {
      var json = JsonNode.Parse(File.ReadAllText(_path))!.AsObject();
      json[member] = value;
      return json;
   }

   public sealed class when_reading_an_earlier_version_with_a_removed_member : Given_the_json_file_of_a_stored_vocab
   {
      readonly StoredVocab _vocabFromText;
      readonly StoredVocab _vocabFromStore;
      readonly StoredVocab _beforeReload;

      public when_reading_an_earlier_version_with_a_removed_member()
      {
         var earlier = CreateFileWithMember("Reading", "たべる");
         earlier["Meaning"] = "to eat";
         File.WriteAllText(_path, earlier.ToJsonString(), Encoding.UTF8);
         var taggregateClass = _files.FindTaggregate(_path)!.Class;
         _vocabFromText = (StoredVocab)_files.DeserializeTaggregate(taggregateClass, Encoding.UTF8.GetString(File.ReadAllBytes(_path)));
         var reader = _container.RootResolver.Resolve<ITaggregateStoreReader>();
         _beforeReload = reader.Get<StoredVocab>(_vocab.Id);
         _container.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
         _vocabFromStore = reader.Get<StoredVocab>(_vocab.Id);
      }

      [XF] public void DeserializeTaggregate_restores_the_same_state_as_the_store_loads_from_the_file() =>
         _vocabFromText.TakeSnapshot().Must().DeepEqual(_vocabFromStore.TakeSnapshot());

      [XF] public void DeserializeTaggregate_recovers_the_earlier_meaning() => _vocabFromText.Meaning.Must().Be("to eat");

      [XF] public void reading_the_text_leaves_the_stores_vocab_unchanged() => _beforeReload.Meaning.Must().Be("");
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _container.StopEngineAndDisposeAsync();
      _folder.Delete(recursive: true);
   }
}
