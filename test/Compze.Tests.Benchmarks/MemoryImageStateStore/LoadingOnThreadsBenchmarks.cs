using BenchmarkDotNet.Attributes;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Internals.SystemCE;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Benchmarks.Serialization;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Tests.Benchmarks.MemoryImageStateStore;

///<summary>What a load of the memory image state store costs on the threads it is declared to load on: 20,000 notes shaped like JAStudio's, a JSON<br/>
/// file each on the disk, which each load reads, deserializes and restores, on one thread, on the machine's physical cores, and on every<br/>
/// hardware thread: <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *LoadingOnThreads*</c>.</summary>
///<remarks>A store kept in files without a load cache, since the notes' snapshot type isn't one MemoryPack serializes, so each load reads every<br/>
/// file: from the operating system's file cache, after the first. Each iteration composes a fresh store over the same files.</remarks>
[MemoryDiagnoser]
public class LoadingOnThreadsBenchmarks
{
   const int Notes = 20_000;
   static readonly DirectoryInfo TheNotesFolder = new(Path.Combine(Path.GetTempPath(), "compze-loading-on-threads-benchmarks"));

   ///<summary>One thread, the physical cores, and every hardware thread.</summary>
   public static IEnumerable<int> ThreadCounts => new[] { 1, Environment.PhysicalCoreCount, Environment.ProcessorCount }.Distinct();

   [ParamsSource(nameof(ThreadCounts))] public int Threads { get; set; }

   IDependencyInjectionContainer _freshStore = null!;

   [GlobalSetup]
   public void WriteTheNotesFiles()
   {
      if(TheNotesFolder.Exists) TheNotesFolder.Delete(recursive: true);
      using var store = AStore(loadingOnThreads: 1);
      store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         for(var index = 0; index < Notes; index++) taggregates.Add(Note.Create(NoteContents.ShapedLikeJAStudios(index, conditions: 0)));
      });
   }

   [GlobalCleanup] public void DeleteTheNotesFiles() => TheNotesFolder.Delete(recursive: true);

   [IterationSetup] public void ComposeAFreshStoreOverTheNotesFiles() => _freshStore = AStore(Threads);

   [IterationCleanup] public void DisposeTheFreshStore() => _freshStore.Dispose();

   [Benchmark] public ChangesFoundInStorage LoadEveryNote() => _freshStore.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   static IDependencyInjectionContainer AStore(int loadingOnThreads)
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.RequireMappedTypesFromAssemblyContaining<Note>()
             .SystemTextJsonTaggregateSnapshotSerializer()
             .MemoryImageStateStore(store => store.Taggregate(Note.Empty)
                                                  .LoadingOnThreads(loadingOnThreads)
                                                  .StoredInJsonFiles(TheNotesFolder, files => files.FolderOf<Note>("notes")))
             .LocalTessagingEngine(_ => {});
      return builder.Build();
   }
}
