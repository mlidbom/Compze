using BenchmarkDotNet.Attributes;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.UnitOfWork;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>What Compze's serializer costs a consumer, measured through the memory image state store on an in-memory file system: a<br/>
/// cold load reads every snapshot file, and writing every taggregate anew serializes every snapshot. The notes are shaped like<br/>
/// JAStudio's: <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *MemoryImageStateStoreSnapshotSerialization*</c>.</summary>
///<remarks>A cold load composes a fresh store each time, so it includes System.Text.Json building its contracts for the snapshot types.<br/>
/// <see cref="SnapshotSerializerAloneBenchmarks"/> measures the serializers warm, apart from the store.</remarks>
[MemoryDiagnoser]
public class MemoryImageStateStoreSnapshotSerializationBenchmarks
{
   const int Notes = 5_000;
   static readonly DirectoryInfo NotesFolder = new(Path.Combine(Path.GetTempPath(), "compze-snapshot-serialization-benchmarks"));

   ///<summary>How many of each note's conditions, values declared as an interface, it holds: none, as JAStudio's notes, or three.</summary>
   [Params(0, 3)] public int ConditionsPerNote { get; set; }

   IDependencyInjectionContainer _populatedStore = null!;
   IReadOnlyList<KeyValuePair<string, string>> _noteFiles = [];
   IDependencyInjectionContainer _freshStore = null!;

   [GlobalSetup]
   public void StoreNotes()
   {
      _populatedStore = BuildStoreContainer();
      _populatedStore.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      _populatedStore.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         for(var index = 0; index < Notes; index++) Note.Create(taggregates, NoteContents.CreateJAStudioStyleContent(index, ConditionsPerNote));
      });
      var files = _populatedStore.RootResolver.Resolve<IInMemoryFileSystem>();
      _noteFiles = [..files.Paths.Select(path => new KeyValuePair<string, string>(path, files.ReadAllText(path)))];
   }

   [GlobalCleanup] public Task DisposePopulatedStoreAsync() => _populatedStore.StopEngineAndDisposeAsync();

   [IterationSetup(Target = nameof(ColdLoadAllNotes))]
   public void ComposeFreshStoreFromNoteFiles()
   {
      _freshStore = BuildStoreContainer();
      var files = _freshStore.RootResolver.Resolve<IInMemoryFileSystem>();
      foreach(var (path, text) in _noteFiles) files.WriteAllText(path, text);
   }

   [IterationCleanup(Target = nameof(ColdLoadAllNotes))] public Task DisposeFreshStoreAsync() => _freshStore.StopEngineAndDisposeAsync();

   [Benchmark] public StorageChanges ColdLoadAllNotes() => _freshStore.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   [Benchmark] public void RewriteAllNotes() => _populatedStore.RootResolver.Resolve<IMemoryImageStateStore>().WriteAllToStorage();

   IDependencyInjectionContainer BuildStoreContainer()
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>()
             .MemoryImageStateStore(store => store.Taggregate(Note.Empty)
                                                  .StoreInJsonFiles(NotesFolder, files => files.UseInMemoryFileSystem().UseFolder<Note>("notes")))
             .LocalTessagingEngine(_ => {});
      return builder.Build();
   }
}
