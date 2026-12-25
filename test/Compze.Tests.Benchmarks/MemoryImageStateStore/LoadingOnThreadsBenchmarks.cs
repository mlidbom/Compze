using BenchmarkDotNet.Attributes;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.SystemBX;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Benchmarks.Serialization;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.UnitOfWork;

namespace Compze.Tests.Benchmarks.MemoryImageStateStore;

///<summary>What a load of the memory image state store costs on the threads it is declared to load on: 80,000 notes shaped like JAStudio's, as<br/>
/// many as JAStudio holds, a JSON file each on the disk, which each load reads, deserializes and restores, and files in no index or in<br/>
/// <see cref="JAStudioStyleIndexes"/>, on one thread and on the machine's physical cores, with the server garbage collector, as JAStudio runs:<br/>
/// <c>$env:DOTNET_gcServer = 1; $env:DOTNET_GCDynamicAdaptationMode = 0; dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *LoadingOnThreads*</c>.</summary>
///<remarks>The garbage collector is set by the environment, since the benchmarks run in this process (<see cref="Program"/>), and the other<br/>
/// benchmarks measure with the workstation garbage collector. BenchmarkDotNet's summary names the one a run had. With the workstation<br/>
/// garbage collector, which collects on one thread, the collections of what a load allocates on 16 threads take much of its time.</remarks>
///<remarks>A store with its storage in files without a load cache, since the notes' snapshot type isn't one MemoryPack serializes, so each load reads every<br/>
/// file: from the operating system's file cache, after the first. Each iteration composes a fresh store over the same files. What a load<br/>
/// with the indexes costs beyond one without them is what building them costs.</remarks>
///<remarks>Not on every hardware thread: a load on the second hardware thread of each core was no faster when the parallel load was measured.</remarks>
[MemoryDiagnoser]
[WarmupCount(1)]
[IterationCount(5)]
[InvocationCount(1)]
public class LoadingOnThreadsBenchmarks
{
   const int Notes = 80_000;
   const int NotesPerUnitOfWork = 5_000;
   static readonly DirectoryInfo NotesFolder = new(Path.Combine(Path.GetTempPath(), "compze-loading-on-threads-benchmarks"));

   ///<summary>One thread, and the physical cores.</summary>
   public static IEnumerable<int> ThreadCounts => new[] { 1, Environment.PhysicalCoreCount }.Distinct();

   [ParamsSource(nameof(ThreadCounts))] public int Threads { get; set; }

   ///<summary>Whether the store files the notes in <see cref="JAStudioStyleIndexes"/>.</summary>
   [ParamsAllValues] public bool UseJAStudioStyleIndexes { get; set; }

   IDependencyInjectionContainer _freshStore = null!;

   [GlobalSetup]
   public async Task WriteNoteFilesAsync()
   {
      if(NotesFolder.Exists) NotesFolder.Delete(recursive: true);
      //refactor: Stop the engine and dispose the setup container in a finally block so a failed load or write also releases the store lock.
      var store = BuildStoreContainer(maxThreads: 1, useJAStudioStyleIndexes: false);
      store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      foreach(var notes in Enumerable.Range(0, Notes).Chunk(NotesPerUnitOfWork))
         store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
            foreach(var note in notes) Note.Create(taggregates, NoteContents.CreateJAStudioStyleContent(note, conditions: 0));
         });
      await store.StopEngineAndDisposeAsync();
   }

   [GlobalCleanup] public void DeleteNoteFiles() => NotesFolder.Delete(recursive: true);

   [IterationSetup] public void ComposeFreshStoreFromNoteFiles() => _freshStore = BuildStoreContainer(Threads, UseJAStudioStyleIndexes);

   [IterationCleanup] public Task DisposeFreshStoreAsync() => _freshStore.StopEngineAndDisposeAsync();

   [Benchmark] public StorageChanges LoadAllNotes() => _freshStore.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   static IDependencyInjectionContainer BuildStoreContainer(int maxThreads, bool useJAStudioStyleIndexes)
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>()
             .MemoryImageStateStore(store => store.LoadOnThreads(maxThreads)
                                                  .StoreInJsonFiles(NotesFolder, files =>
                                                   {
                                                      files.Taggregate(Note.Empty, folder: "notes");
                                                      if(useJAStudioStyleIndexes) JAStudioStyleIndexes.DeclareIndexes(files);
                                                   }))
             .LocalTessagingEngine(_ => {});
      return builder.Build();
   }
}
