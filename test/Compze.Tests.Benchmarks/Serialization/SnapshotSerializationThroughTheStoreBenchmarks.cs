using BenchmarkDotNet.Attributes;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>What Compze's two serializers cost a consumer, measured through the memory image state store on a file system in memory: a<br/>
/// cold load reads every snapshot file, and writing every taggregate anew serializes every snapshot. The notes are shaped like<br/>
/// JAStudio's: <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *ThroughTheStore*</c>.</summary>
///<remarks>A cold load composes a fresh store each time, so it includes System.Text.Json building its contracts for the snapshot types,<br/>
/// which Newtonsoft's settings, static in Compze.Serialization.Newtonsoft, keep from one store to the next.<br/>
/// <see cref="SnapshotSerializerAloneBenchmarks"/> measures the serializers warm, apart from the store.</remarks>
[MemoryDiagnoser]
public class SnapshotSerializationThroughTheStoreBenchmarks
{
   const int Notes = 5_000;
   static readonly DirectoryInfo TheNotesFolder = new(Path.Combine(Path.GetTempPath(), "compze-snapshot-serialization-benchmarks"));

   [Params(CompzeSerializer.Newtonsoft, CompzeSerializer.SystemTextJson)] public CompzeSerializer Serializer { get; set; }

   ///<summary>How many of each note's conditions, values declared as an interface, it holds: none, as JAStudio's notes, or three.</summary>
   [Params(0, 3)] public int ConditionsPerNote { get; set; }

   IDependencyInjectionContainer _storeHoldingTheNotes = null!;
   IReadOnlyList<KeyValuePair<string, string>> _theNotesFiles = [];
   IDependencyInjectionContainer _freshStore = null!;

   [GlobalSetup]
   public void StoreTheNotes()
   {
      _storeHoldingTheNotes = AStore();
      _storeHoldingTheNotes.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      _storeHoldingTheNotes.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         for(var index = 0; index < Notes; index++) taggregates.Add(Note.Create(NoteContents.ShapedLikeJAStudios(index, ConditionsPerNote)));
      });
      var files = _storeHoldingTheNotes.RootResolver.Resolve<IFileSystemInMemory>();
      _theNotesFiles = [..files.Paths.Select(path => new KeyValuePair<string, string>(path, files.ReadAllText(path)))];
   }

   [GlobalCleanup] public void DisposeTheStore() => _storeHoldingTheNotes.Dispose();

   [IterationSetup(Target = nameof(LoadEveryNoteCold))]
   public void ComposeAFreshStoreOverTheNotesFiles()
   {
      _freshStore = AStore();
      var files = _freshStore.RootResolver.Resolve<IFileSystemInMemory>();
      foreach(var (path, text) in _theNotesFiles) files.WriteAllText(path, text);
   }

   [IterationCleanup(Target = nameof(LoadEveryNoteCold))] public void DisposeTheFreshStore() => _freshStore.Dispose();

   [Benchmark] public ChangesFoundInStorage LoadEveryNoteCold() => _freshStore.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   [Benchmark] public void WriteEveryNoteAnew() => _storeHoldingTheNotes.RootResolver.Resolve<IMemoryImageStateStore>().WriteAllToStorage();

   IDependencyInjectionContainer AStore()
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>()
             .TaggregateSnapshotSerializerOf(Serializer)
             .MemoryImageStateStore(store => store.Taggregate(Note.Empty)
                                                  .StoredInJsonFiles(TheNotesFolder, files => files.OnAFileSystemInMemory().FolderOf<Note>("notes")))
             .LocalTessagingEngine(_ => {});
      return builder.Build();
   }
}
