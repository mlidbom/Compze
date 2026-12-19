using BenchmarkDotNet.Attributes;
using Compze.Abstractions.Configuration;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Serialization.SystemTextJson.Wiring;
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

///<summary>What a start of a memory image state store kept in PostgreSQL's tables costs: 8,400 notes of about 5,000 characters of JSON each, as<br/>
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
   const string ConnectionStringName = "LoadingFromTablesBenchmarks";

   static readonly DirectoryInfo TheCacheFolder = new(Path.Combine(Path.GetTempPath(), "compze-loading-from-tables-benchmarks"));

   static string MasterConnectionString => Environment.GetEnvironmentVariable("COMPZE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")
                                        ?? throw new InvalidOperationException("COMPZE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING names no PostgreSQL server.");

   IDependencyInjectionContainer _freshStore = null!;
   int _changes;

   ///<summary>Creates the database anew, fills it with the notes, and has a store load them once, which writes the cache.</summary>
   [GlobalSetup]
   public async Task FillTheTablesAndTheCacheAsync()
   {
      ExecuteOnTheServer($"DROP DATABASE IF EXISTS {Database} WITH (FORCE)");
      ExecuteOnTheServer($"CREATE DATABASE {Database}");
      if(TheCacheFolder.Exists) TheCacheFolder.Delete(recursive: true);
      var store = AStore(startingFromACache: true);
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
   public void DropTheTablesAndTheCache()
   {
      NpgsqlConnection.ClearAllPools();
      ExecuteOnTheServer($"DROP DATABASE IF EXISTS {Database} WITH (FORCE)");
      if(TheCacheFolder.Exists) TheCacheFolder.Delete(recursive: true);
   }

   [IterationSetup(Target = nameof(EveryRowRead))]
   public void ComposeAFreshStoreWithNoCache() => _freshStore = AStore(startingFromACache: false);

   [IterationSetup(Target = nameof(ThroughACacheHoldingNothing))]
   public void DeleteTheCacheAndComposeAFreshStore()
   {
      if(Directory.Exists(TheCacheFolder.FullName)) Directory.Delete(TheCacheFolder.FullName, recursive: true);
      _freshStore = AStore(startingFromACache: true);
   }

   [IterationSetup(Target = nameof(ThroughACacheHoldingEveryRow))]
   public void ComposeAFreshStore() => _freshStore = AStore(startingFromACache: true);

   ///<summary>Has a store change <see cref="ChangedNotes"/> notes, as a running application does between its starts, then composes a fresh one.</summary>
   [IterationSetup(Target = nameof(ThroughACacheMissingTheRowsChangedSinceItWasWritten))]
   public async Task ChangeSomeNotesAndComposeAFreshStoreAsync()
   {
      var store = AStore(startingFromACache: true);
      var memoryImage = store.RootResolver.Resolve<IMemoryImageStateStore>();
      memoryImage.LoadFromStorage();
      var change = ++_changes;
      store.ScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         foreach(var note in store.RootResolver.Resolve<ITaggregateStoreBulkReader>().ReferencesToAll<CachedNote>().Take(ChangedNotes))
            taggregates.GetForUpdate<CachedNote>(note.Id).ChangeAnswer($"The answer as of change {change}.");
      });
      await store.StopTheEngineAndDisposeAsync();

      _freshStore = AStore(startingFromACache: true);
   }

   [IterationCleanup] public Task DisposeTheFreshStoreAsync() => _freshStore.StopTheEngineAndDisposeAsync();

   [Benchmark(Baseline = true)] public ChangesFoundInStorage EveryRowRead() => Load();

   [Benchmark] public ChangesFoundInStorage ThroughACacheHoldingNothing() => Load();

   [Benchmark] public ChangesFoundInStorage ThroughACacheHoldingEveryRow() => Load();

   [Benchmark] public ChangesFoundInStorage ThroughACacheMissingTheRowsChangedSinceItWasWritten() => Load();

   ChangesFoundInStorage Load() => _freshStore.RootResolver.Resolve<IMemoryImageStateStore>().LoadFromStorage();

   static IDependencyInjectionContainer AStore(bool startingFromACache)
   {
      IContainerBuilder builder = new MicrosoftContainerBuilder();
      builder.Registrar.Register(Singleton.For<IConfigurationParameterProvider>().CreatedBy(() => new TheBenchmarksDatabase()));
      builder.Registrar.PgSqlDomainDatabase(ConnectionStringName)
             .PgSqlMemoryImageStateStoreSqlLayer()
             .RequireMappedTypesFromAssemblyContaining<Note>()
             .SystemTextJsonTaggregateSnapshotSerializer()
             .MemoryImageStateStore(store => store.Taggregate(CachedNote.Empty)
                                                  .StoredInTheDomainDatabase(rows =>
                                                   {
                                                      if(startingFromACache) rows.StartingFromAMemoryPackCache(TheCacheFolder);
                                                      rows.ClassNamed<CachedNote>("note");
                                                   }))
             .LocalTessagingEngine(_ => {});
      return builder.Build();
   }

   static void ExecuteOnTheServer(string sql)
   {
      using var connection = new NpgsqlConnection(MasterConnectionString);
      connection.Open();
      using var command = new NpgsqlCommand(sql, connection);
      command.ExecuteNonQuery();
   }

   ///<summary>The benchmarks' database's connection string, by whatever name a store asks for it.</summary>
   sealed class TheBenchmarksDatabase : IConfigurationParameterProvider
   {
      public string GetString(string parameterName, string? valueIfMissing = null) => new NpgsqlConnectionStringBuilder(MasterConnectionString) { Database = Database }.ConnectionString;
   }
}
