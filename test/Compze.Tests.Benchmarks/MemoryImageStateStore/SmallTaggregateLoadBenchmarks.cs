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

///<summary>What a load of a memory image state store that holds a few taggregates costs, in time and in processor time: 10 notes, a JSON<br/>
/// file each on the disk, filed in the 18 <see cref="JAStudioStyleIndexes"/>, loaded on one thread and on the machine's physical cores, as a<br/>
/// store of an application's specifications loads at each start:<br/>
/// <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *SmallTaggregateLoad*</c>.</summary>
///<remarks>A load of so few gains nothing from threads: what it costs on the physical cores beyond what it costs on one thread is what<br/>
/// starting threads costs it. Each operation reloads the same store, as <see cref="IMemoryImageStateStore.LoadFromStorage"/> does, from<br/>
/// the operating system's file cache.</remarks>
[MemoryDiagnoser]
[ProcessorTimeDiagnoser]
public class SmallTaggregateLoadBenchmarks
{
   const int Notes = 10;
   static readonly DirectoryInfo NotesFolder = new(Path.Combine(Path.GetTempPath(), "compze-loading-a-few-taggregates-benchmarks"));

   ///<summary>One thread, and the physical cores.</summary>
   public static IEnumerable<int> ThreadCounts => new[] { 1, Environment.PhysicalCoreCount }.Distinct();

   [ParamsSource(nameof(ThreadCounts))] public int Threads { get; set; }

   IDependencyInjectionContainer _store = null!;

   [GlobalSetup]
   public async Task WriteNoteFilesAndComposeStoreAsync()
   {
      if(NotesFolder.Exists) NotesFolder.Delete(recursive: true);
      //refactor: Stop the engine and dispose the writer in a finally block so a failed load or write also releases the store lock.
      var writer = BuildStoreContainer(maxThreads: 1);
      writer.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      writer.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         foreach(var note in Enumerable.Range(0, Notes)) Note.Create(taggregates, NoteContents.ShapedLikeJAStudios(note, conditions: 0));
      });
      await writer.StopTheEngineAndDisposeAsync();

      _store = BuildStoreContainer(Threads);
   }

   [GlobalCleanup]
   public async Task DisposeStoreAndDeleteNoteFilesAsync()
   {
      await _store.StopTheEngineAndDisposeAsync();
      NotesFolder.Delete(recursive: true);
   }

   [Benchmark] public ChangesFoundInStorage LoadAllNotes() => _store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   static IDependencyInjectionContainer BuildStoreContainer(int maxThreads)
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>()
             .MemoryImageStateStore(store =>
              {
                 store.Taggregate(Note.Empty)
                      .LoadOnThreads(maxThreads)
                      .StoreInJsonFiles(NotesFolder, files => files.FolderOf<Note>("notes"));
                 JAStudioStyleIndexes.DeclareIndexes(store);
              })
             .LocalTessagingEngine(_ => {});
      return builder.Build();
   }
}
