using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Teventive;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The <see cref="ITaggregateJsonFiles"/> of a memory image state store persisting vocabs in "vocab" and sentences in "sentences", in a<br/>
/// fresh folder of its own, after a unit of work has added a vocab, "taberu", and a sentence: on the disk, and on an in-memory file system.<br/>
/// What the store wrote is specified on both. How the paths are read is the same on either, and is specified on an in-memory file system.</summary>
public abstract class Given_a_memory_image_state_store_stored_in_json_files_after_a_unit_of_work_adds_a_vocab_and_a_sentence : UniversalTestBase
{
   readonly DirectoryInfo _folder = TestProcessDirectory.GetUnusedSubdirectoryPath("compze-memory-image-state-store-json-files");
   readonly IComponentRegistrar _registrar;
   readonly IDependencyInjectionContainer _container;

   Given_a_memory_image_state_store_stored_in_json_files_after_a_unit_of_work_adds_a_vocab_and_a_sentence(bool useInMemoryFileSystem)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.MemoryImageStateStore(store => store.Taggregate(dependencies => new StoredVocab(dependencies))
                                                 .Taggregate(dependencies => new StoredSentence(dependencies))
                                                 .StoreInJsonFiles(_folder, files =>
                                                  {
                                                     if(useInMemoryFileSystem) files.UseInMemoryFileSystem();
                                                     files.UseFolder<StoredVocab>("vocab")
                                                          .UseFolder<StoredSentence>("sentences");
                                                  }));
      builder.Registrar.LocalTessagingEngine(_ => {});
      _registrar = builder.Registrar;
      _container = builder.Build();
      RunInUnitOfWork(taggregates =>
      {
         StoredVocab.Create(taggregates, VocabId, "taberu");
         StoredSentence.Create(taggregates, SentenceId, "taberu yo");
      });
   }

   EntityId VocabId { get; } = new(Guid.NewGuid());

   EntityId SentenceId { get; } = new(Guid.NewGuid());

   ITaggregateJsonFiles JsonFiles => _container.RootResolver.Resolve<ITaggregateJsonFiles>();

   ITaggregateStoreReader Reader => _container.RootResolver.Resolve<ITaggregateStoreReader>();

   ///<summary>The vocab and the sentence the store holds, each as an <see cref="ITaggregate"/>, as code that holds taggregates of several<br/>
   /// classes through a type they share holds them.</summary>
   IReadOnlyList<ITaggregate> VocabAndSentenceTaggregates => [Reader.Get<StoredVocab>(VocabId), Reader.Get<StoredSentence>(SentenceId)];

   ///<summary>The paths <see cref="ITaggregateJsonFiles.GetPath{TTaggregate}"/> gives the vocab's class and id, and the sentence's.</summary>
   IReadOnlyList<string> VocabAndSentencePathsByClassAndId => [JsonFiles.GetPath<StoredVocab>(VocabId), JsonFiles.GetPath<StoredSentence>(SentenceId)];

   void RunInUnitOfWork(Action<ITaggregateStoreUpdater> work) =>
      _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.Resolve<ITaggregateStoreUpdater>()));

   ///<summary>The full path of every file in the class folder <paramref name="classFolder"/>, at any depth, as the file system lists them.</summary>
   private protected abstract IReadOnlyList<string> GetFiles(string classFolder);

   private protected abstract string ReadAllText(string path);

   ///<summary>The class and id of the taggregate whose file <paramref name="path"/> is, as data a failed assertion shows, or null.</summary>
   object? FindTaggregate(string path) => JsonFiles.FindTaggregate(path) is {} it ? new { Class = it.Class.FullName, it.Id.Value } : null;

   object VocabFileTaggregate => new { Class = typeof(StoredVocab).FullName, VocabId.Value };

   object SentenceFileTaggregate => new { Class = typeof(StoredSentence).FullName, SentenceId.Value };

   static string GetExpectedVocabJson(EntityId id, string question, string meaning) => SnapshotTexts.GetExpectedSnapshotJson(new StoredVocabSnapshot(id, question, meaning));

   ///<summary>The file of the taggregate <paramref name="id"/> in the layout, &lt;first two hex digits of the id&gt;/&lt;id&gt;.json, under <paramref name="classFolder"/>.</summary>
   static string GetExpectedFilePath(string classFolder, EntityId id) => Path.Combine(classFolder, id.Value.ToString("N")[..2], $"{id.Value}.json");

   string GetClassFolder(string name) => Path.Combine(_folder.FullName, name);

   protected override async Task DisposeAsyncInternal()
   {
      await _container.StopEngineAndDisposeAsync();
      if(_folder.Exists) _folder.Delete(recursive: true);
   }

   public class on_the_disk() : Given_a_memory_image_state_store_stored_in_json_files_after_a_unit_of_work_adds_a_vocab_and_a_sentence(useInMemoryFileSystem: false)
   {
      private protected override IReadOnlyList<string> GetFiles(string classFolder) =>
         Directory.Exists(GetClassFolder(classFolder)) ? [..Directory.EnumerateFiles(GetClassFolder(classFolder), "*", SearchOption.AllDirectories)] : [];

      private protected override string ReadAllText(string path) => File.ReadAllText(path);

      [PCT] public void ITaggregateJsonFiles_is_registered() => _registrar.IsRegistered<ITaggregateJsonFiles>().Must().BeTrue();

      [PCT] public void the_file_at_the_vocabs_GetPath_holds_what_compzes_serializer_makes_of_its_snapshot() =>
         ReadAllText(JsonFiles.GetPath<StoredVocab>(VocabId)).Must().Be(GetExpectedVocabJson(VocabId, "taberu", ""));

      [PCT] public void FindTaggregate_each_file_in_the_vocab_folder_gives_the_vocab_alone() => GetFiles("vocab").Select(FindTaggregate).Must().SequenceEqual([VocabFileTaggregate]);

      [PCT] public void FindTaggregate_each_file_in_the_sentences_folder_gives_the_sentence_alone() => GetFiles("sentences").Select(FindTaggregate).Must().SequenceEqual([SentenceFileTaggregate]);

      [PCT] public void GetPath_the_vocab_and_the_sentence_each_passed_as_an_ITaggregate_is_GetPath_its_class_and_id() =>
         VocabAndSentenceTaggregates.Select(it => JsonFiles.GetPath(it)).Must().SequenceEqual(VocabAndSentencePathsByClassAndId);

      public sealed class and_a_unit_of_work_deletes_the_vocab : on_the_disk
      {
         readonly string _vocabFile;

         public and_a_unit_of_work_deletes_the_vocab()
         {
            _vocabFile = GetFiles("vocab").Single();
            RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).Delete());
         }

         [PCT] public void the_vocab_folder_holds_no_file() => GetFiles("vocab").Must().BeEmpty();

         [PCT] public void FindTaggregate_the_deleted_file_is_still_the_vocab() => FindTaggregate(_vocabFile).Must().DeepEqual(VocabFileTaggregate);
      }
   }

   public class on_an_in_memory_file_system() : Given_a_memory_image_state_store_stored_in_json_files_after_a_unit_of_work_adds_a_vocab_and_a_sentence(useInMemoryFileSystem: true)
   {
      IInMemoryFileSystem FileSystem => _container.RootResolver.Resolve<IInMemoryFileSystem>();

      private protected override IReadOnlyList<string> GetFiles(string classFolder) =>
         [..FileSystem.Paths.Where(it => it.StartsWith(GetClassFolder(classFolder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))];

      private protected override string ReadAllText(string path) => FileSystem.ReadAllText(path);

      EntityId UnstoredVocabId { get; } = new(Guid.NewGuid());

      [PCT] public void ITaggregateJsonFiles_is_registered() => _registrar.IsRegistered<ITaggregateJsonFiles>().Must().BeTrue();

      [PCT] public void the_file_at_the_vocabs_GetPath_holds_what_compzes_serializer_makes_of_its_snapshot() =>
         ReadAllText(JsonFiles.GetPath<StoredVocab>(VocabId)).Must().Be(GetExpectedVocabJson(VocabId, "taberu", ""));

      [PCT] public void FindTaggregate_each_file_in_the_vocab_folder_gives_the_vocab_alone() => GetFiles("vocab").Select(FindTaggregate).Must().SequenceEqual([VocabFileTaggregate]);

      [PCT] public void FindTaggregate_each_file_in_the_sentences_folder_gives_the_sentence_alone() => GetFiles("sentences").Select(FindTaggregate).Must().SequenceEqual([SentenceFileTaggregate]);

      [PCT] public void GetPath_the_vocab_and_the_sentence_each_passed_as_an_ITaggregate_is_GetPath_its_class_and_id() =>
         VocabAndSentenceTaggregates.Select(it => JsonFiles.GetPath(it)).Must().SequenceEqual(VocabAndSentencePathsByClassAndId);

      [PCT] public void nothing_is_written_to_the_disk() => Directory.Exists(_folder.FullName).Must().BeFalse();

      [PCT] public void GetPath_a_vocab_the_store_does_not_hold_is_its_file_in_the_layout_under_the_vocab_folder() =>
         JsonFiles.GetPath<StoredVocab>(UnstoredVocabId).Must().Be(GetExpectedFilePath(GetClassFolder("vocab"), UnstoredVocabId));

      [PCT] public void there_is_no_file_at_GetPath_a_vocab_the_store_does_not_hold() =>
         FileSystem.Paths.Must().Satisfy(it => !it.Contains(JsonFiles.GetPath<StoredVocab>(UnstoredVocabId), StringComparer.OrdinalIgnoreCase));

      [PCT] public void FindTaggregate_GetPath_a_vocab_the_store_does_not_hold_is_that_vocab() =>
         FindTaggregate(JsonFiles.GetPath<StoredVocab>(UnstoredVocabId)).Must().DeepEqual(new { Class = typeof(StoredVocab).FullName, UnstoredVocabId.Value });

      [PCT] public void FindTaggregate_the_vocabs_path_in_upper_case_is_the_vocab() =>
         FindTaggregate(JsonFiles.GetPath<StoredVocab>(VocabId).ToUpperInvariant()).Must().DeepEqual(VocabFileTaggregate);

      [PCT] public void FindTaggregate_the_vocabs_path_with_forward_slashes_is_the_vocab() =>
         FindTaggregate(JsonFiles.GetPath<StoredVocab>(VocabId).Replace(Path.DirectorySeparatorChar, '/')).Must().DeepEqual(VocabFileTaggregate);

      [PCT] public void FindTaggregate_the_vocabs_file_name_in_its_layout_under_the_stores_own_folder_is_null() =>
         FindTaggregate(GetExpectedFilePath(GetClassFolder(".state-store"), VocabId)).Must().BeNull();

      [PCT] public void FindTaggregate_a_text_file_in_the_vocab_folder_is_null() => FindTaggregate(Path.Combine(GetClassFolder("vocab"), "notes.txt")).Must().BeNull();

      [PCT] public void FindTaggregate_a_json_file_in_the_vocab_folder_not_named_by_an_id_is_null() =>
         FindTaggregate(Path.Combine(GetClassFolder("vocab"), VocabId.Value.ToString("N")[..2], "notes.json")).Must().BeNull();

      [PCT] public void FindTaggregate_the_vocabs_file_name_directly_in_the_vocab_folder_is_null() =>
         FindTaggregate(Path.Combine(GetClassFolder("vocab"), $"{VocabId.Value}.json")).Must().BeNull();

      [PCT] public void FindTaggregate_the_vocabs_file_in_its_layout_under_a_folder_outside_the_store_is_null() =>
         FindTaggregate(GetExpectedFilePath(Path.Combine(Path.GetTempPath(), "another-folder", "vocab"), VocabId)).Must().BeNull();

      [PCT] public void FindTaggregate_a_relative_path_throws() => Invoking(() => JsonFiles.FindTaggregate(GetExpectedFilePath("vocab", VocabId))).Must().Throw<Exception>();

      [PCT] public void GetPath_a_class_the_store_does_not_persist_throws_naming_the_class() =>
         Invoking(() => JsonFiles.GetPath<StoredDeck>(EntityId.New())).Must().Throw<Exception>().Which.Message.Must().Contain(typeof(StoredDeck).FullName!);

      [PCT] public void GetPath_a_taggregate_passed_as_an_ITaggregate_of_a_class_the_store_does_not_persist_throws_naming_the_class() =>
         Invoking(() => JsonFiles.GetPath(DeckAsTaggregate)).Must().Throw<Exception>().Which.Message.Must().Contain(typeof(StoredDeck).FullName!);

      [PCT] public void GetPath_a_taggregate_passed_as_an_ITaggregate_of_a_class_derived_from_a_class_the_store_persists_throws_naming_the_class() =>
         Invoking(() => JsonFiles.GetPath(DerivedVocabAsTaggregate)).Must().Throw<Exception>().Which.Message.Must().Contain(typeof(DerivedStoredVocab).FullName!);

      ///<summary>A new <see cref="StoredDeck"/>, a class the store doesn't persist, as an <see cref="ITaggregate"/>.</summary>
      ITaggregate DeckAsTaggregate
      {
         get
         {
            var deck = StoredDeck.Empty(ContainerTaggregateDependencies);
            deck.PublishCreated(new EntityId(Guid.NewGuid()));
            return deck;
         }
      }

      ///<summary>A new <see cref="DerivedStoredVocab"/>, of a class derived from <see cref="StoredVocab"/>, which the store persists, as an<br/>
      /// <see cref="ITaggregate"/>.</summary>
      ITaggregate DerivedVocabAsTaggregate => DerivedStoredVocab.Create(ContainerTaggregateDependencies, new EntityId(Guid.NewGuid()));

      TaggregateDependencies ContainerTaggregateDependencies => _container.RootResolver.Resolve<TaggregateDependencies>();

      ///<summary>A vocab of a class derived from <see cref="StoredVocab"/>: a store persists exactly the classes declared for it, so a store<br/>
      /// that persists <see cref="StoredVocab"/> doesn't persist this one.</summary>
      sealed class DerivedStoredVocab : StoredVocab
      {
         public DerivedStoredVocab(TaggregateDependencies dependencies) : base(dependencies) {}

         static readonly TeventRouting<DerivedStoredVocab, IStoredVocabTevent> DerivedAppliers = Appliers.Extend<DerivedStoredVocab>(_ => {});

         protected override TeventRouting TeventAppliers => DerivedAppliers;

         internal static DerivedStoredVocab Create(TaggregateDependencies dependencies, EntityId id)
         {
            var vocab = new DerivedStoredVocab(dependencies);
            vocab.PublishCreated(id, "taberu");
            return vocab;
         }
      }

      public sealed class and_a_unit_of_work_deletes_the_vocab : on_an_in_memory_file_system
      {
         readonly string _vocabFile;

         public and_a_unit_of_work_deletes_the_vocab()
         {
            _vocabFile = GetFiles("vocab").Single();
            RunInUnitOfWork(taggregates => taggregates.GetForUpdate<StoredVocab>(VocabId).Delete());
         }

         [PCT] public void the_vocab_folder_holds_no_file() => GetFiles("vocab").Must().BeEmpty();

         [PCT] public void FindTaggregate_the_deleted_file_is_still_the_vocab() => FindTaggregate(_vocabFile).Must().DeepEqual(VocabFileTaggregate);
      }

      public class when_FindTaggregate_is_called_with_the_vocabs_path_and_its_upper_case_form : on_an_in_memory_file_system
      {
         readonly TaggregateFileIdentity _vocabByPath;
         readonly TaggregateFileIdentity _vocabByUppercasePath;
         readonly TaggregateFileIdentity _sentenceByPath;

         public when_FindTaggregate_is_called_with_the_vocabs_path_and_its_upper_case_form()
         {
            _vocabByPath = JsonFiles.FindTaggregate(JsonFiles.GetPath<StoredVocab>(VocabId))!;
            _vocabByUppercasePath = JsonFiles.FindTaggregate(JsonFiles.GetPath<StoredVocab>(VocabId).ToUpperInvariant())!;
            _sentenceByPath = JsonFiles.FindTaggregate(JsonFiles.GetPath<StoredSentence>(SentenceId))!;
         }

         [PCT] public void the_two_are_equal_by_Equals_and_by_the_equality_operator_and_have_the_same_hash_code() =>
            new { ByEquals = _vocabByPath.Equals(_vocabByUppercasePath), ByOperator = _vocabByPath == _vocabByUppercasePath, SameHashCode = _vocabByPath.GetHashCode() == _vocabByUppercasePath.GetHashCode() }
              .Must().DeepEqual(new { ByEquals = true, ByOperator = true, SameHashCode = true });

         [PCT] public void the_vocabs_and_the_sentences_are_not_equal_by_the_inequality_operator() => (_vocabByPath != _sentenceByPath).Must().BeTrue();
      }
   }
}
