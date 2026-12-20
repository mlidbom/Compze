using BenchmarkDotNet.Attributes;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.MemoryPack;
using Compze.Teventive.MemoryImageStateStore.PostgreSql.Wiring;
using Compze.Teventive.TaggregateStores;
using Compze.Tests.Benchmarks.Serialization;
using Compze.TypeIdentifiers.DependencyInjection;
using Npgsql;
using Compze.UnitOfWork;

namespace Compze.Tests.Benchmarks.MemoryImageStateStore;

///<summary>What a start of a memory image state store with its storage in PostgreSQL's tables costs: 8,400 notes of about 5,000 characters of JSON each, as<br/>
/// Cloyt's hub holds, loaded on the machine's physical cores, by reading every row, through a MemoryPack cache that holds nothing, through<br/>
/// one that holds every row, and through one that misses the 100 rows changed since it was written:<br/>
/// <c>dotnet run -c Release --project test/Compze.Tests.Benchmarks -- --filter *LoadingFromTables*</c>.</summary>
///<remarks>The tables are in a database of their own, <see cref="Database"/>, which each run creates anew on the PostgreSQL server that<br/>
/// <c>COMPZE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING</c> reaches, and drops at its end. Run it on the<br/>
/// server's machine to measure a load from a local database, and on another to measure it over the network. Each iteration composes a fresh<br/>
/// store, as an application's start does, and the cache is in the temporary folder.</remarks>
[MemoryDiagnoser]
[WarmupCount(2)]
[IterationCount(10)]
[InvocationCount(1)]
public class LoadingFromTablesBenchmarks
{
   const int Notes = 8_400;
   const int ChangedNotes = 100;
   const int NotesPerUnitOfWork = 500;
   const string Database = "compze_memory_image_load_benchmark";
   const string DomainDatabaseName = "LoadingFromTablesBenchmarks";

   static readonly DirectoryInfo CacheFolder = new(Path.Combine(Path.GetTempPath(), "compze-loading-from-tables-benchmarks"));

   static string MasterConnectionString => Environment.GetEnvironmentVariable("COMPZE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")
                                        ?? throw new InvalidOperationException("COMPZE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING names no PostgreSQL server.");

   IDependencyInjectionContainer _freshStore = null!;
   int _changes;

   ///<summary>Creates the database anew, fills it with the notes, and has a store load them once, which writes the cache.</summary>
   [GlobalSetup]
   public async Task PopulateTablesAndCacheAsync()
   {
      ExecuteOnServer($"DROP DATABASE IF EXISTS {Database} WITH (FORCE)");
      ExecuteOnServer($"CREATE DATABASE {Database}");
      if(CacheFolder.Exists) CacheFolder.Delete(recursive: true);
      //refactor: Stop the engine and dispose the setup container in a finally block so a failed load or write also releases the store lock.
      var store = BuildStoreContainer(useLoadCache: true);
      store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      foreach(var notes in Enumerable.Range(0, Notes).Chunk(NotesPerUnitOfWork))
         store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
         {
            var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
            foreach(var note in notes) CachedNote.Numbered(taggregates, note);
         });
      store.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();
      await store.StopTheEngineAndDisposeAsync();
   }

   [GlobalCleanup]
   public void DropDatabaseAndDeleteCache()
   {
      NpgsqlConnection.ClearAllPools();
      ExecuteOnServer($"DROP DATABASE IF EXISTS {Database} WITH (FORCE)");
      if(CacheFolder.Exists) CacheFolder.Delete(recursive: true);
   }

   [IterationSetup(Target = nameof(LoadAllRowsWithoutCache))]
   public void ComposeFreshStoreWithoutCache() => _freshStore = BuildStoreContainer(useLoadCache: false);

   [IterationSetup(Target = nameof(LoadWithEmptyCache))]
   public void DeleteCacheAndComposeFreshStore()
   {
      if(Directory.Exists(CacheFolder.FullName)) Directory.Delete(CacheFolder.FullName, recursive: true);
      _freshStore = BuildStoreContainer(useLoadCache: true);
   }

   [IterationSetup(Target = nameof(LoadWithFullCache))]
   public void ComposeFreshStore() => _freshStore = BuildStoreContainer(useLoadCache: true);

   ///<summary>Has a store change <see cref="ChangedNotes"/> notes, as a running application does between its starts, then composes a fresh one.</summary>
   [IterationSetup(Target = nameof(LoadWithPartiallyStaleCache))]
   public async Task ChangeNotesAndComposeFreshStoreAsync()
   {
      //refactor: Stop the engine and dispose the setup container in a finally block so a failed load or write also releases the store lock.
      var store = BuildStoreContainer(useLoadCache: true);
      var memoryImage = store.RootResolver.Resolve<IMemoryImageStateStore>();
      memoryImage.LoadFromStorage();
      var change = ++_changes;
      store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         foreach(var note in store.RootResolver.Resolve<ITaggregateStoreBulkReader>().GetAllReferences<CachedNote>().Take(ChangedNotes))
            taggregates.GetForUpdate<CachedNote>(note.Id).ChangeAnswer($"The answer as of change {change}.");
      });
      await store.StopTheEngineAndDisposeAsync();

      _freshStore = BuildStoreContainer(useLoadCache: true);
   }

   [IterationCleanup] public Task DisposeFreshStoreAsync() => _freshStore.StopTheEngineAndDisposeAsync();

   [Benchmark(Baseline = true)] public ChangesFoundInStorage LoadAllRowsWithoutCache() => Load();

   [Benchmark] public ChangesFoundInStorage LoadWithEmptyCache() => Load();

   [Benchmark] public ChangesFoundInStorage LoadWithFullCache() => Load();

   [Benchmark] public ChangesFoundInStorage LoadWithPartiallyStaleCache() => Load();

   ChangesFoundInStorage Load() => _freshStore.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   static IDependencyInjectionContainer BuildStoreContainer(bool useLoadCache)
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.PgSqlDomainDatabase(DomainDatabaseName, new NpgsqlConnectionStringBuilder(MasterConnectionString) { Database = Database }.ConnectionString)
             .PgSqlMemoryImageStateStoreSqlLayer()
             .RequireMappedTypesFromAssemblyContaining<Note>()
             .MemoryImageStateStore(store => store.Taggregate(CachedNote.Empty)
                                                  .StoreInDomainDatabase(rows =>
                                                   {
                                                      if(useLoadCache) rows.StartingFromAMemoryPackCache(CacheFolder);
                                                   }))
             .LocalTessagingEngine(_ => {});
      return builder.Build();
   }

   static void ExecuteOnServer(string sql)
   {
      using var connection = new NpgsqlConnection(MasterConnectionString);
      connection.Open();
      using var command = new NpgsqlCommand(sql, connection);
      command.ExecuteNonQuery();
   }
}
