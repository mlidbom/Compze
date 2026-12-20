using System.Diagnostics;
using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.SerializedData;
using Compze.SerializedDataMigrations.Specifications.TheStoredTypes;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.DocumentDb.MicrosoftSql.Wiring;
using Compze.DocumentDb.MySql.Wiring;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Tessaging.MicrosoftSql.Wiring;
using Compze.Tessaging.MySql.Wiring;
using Compze.Tessaging.PostgreSql.Wiring;
using Compze.Teventive.MemoryImageStateStore;
using Compze.Teventive.MemoryImageStateStore.MemoryPack;
using Compze.Teventive.MemoryImageStateStore.MicrosoftSql.Wiring;
using Compze.Teventive.MemoryImageStateStore.MySql.Wiring;
using Compze.Teventive.MemoryImageStateStore.PostgreSql.Wiring;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.MicrosoftSql.Wiring;
using Compze.Teventive.TeventStore.MySql.Wiring;
using Compze.Teventive.TeventStore.PostgreSql.Wiring;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

namespace Compze.SerializedDataMigrations.Specifications.TestInfrastructure;

///<summary>The domain database of an application, of the current test's persistence layer, which the containers of the application's<br/>
/// builds of version 0 and of version 1 use, one after another, as its deployments do (<see cref="TheBuilds"/>): its memory images, its<br/>
/// tevent stores and document dbs, its endpoints, and the program that migrates the database's serialized data.</summary>
public abstract class AnApplicationsDomainDatabase : UniversalTestBase
{
   protected const string DatabaseName = "Office";

   readonly IDependencyInjectionContainer _root;
   readonly List<IDependencyInjectionContainer> _containers = [];
   readonly List<IDependencyInjectionContainer> _containersWithAnEngine = [];

   protected AnApplicationsDomainDatabase()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      //The builds compose the database differently, and use it one after another: the pool leaves the schema to them, as production does.
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers);
      _root = builder.Build();
   }

   ///<summary>The id of the receipt book the memory images and the tevent stores store.</summary>
   protected EntityId TheBooksId { get; } = new(Guid.NewGuid());

   ///<summary>The receipts the specifications store, as the build of version 1 has them.</summary>
   protected static IReadOnlyList<Receipt> TheReceipts { get; } =
   [
      new(Guid.Parse("6d1f4b2a-0c3e-4f59-8a71-2b9c0d4e5f61"), accepted: true, refusalReason: null),
      new(Guid.Parse("a2e4c6b8-1d3f-4a5c-9e7b-0f2d4c6e8a92"), accepted: false, refusalReason: "Too late")
   ];

   ///<summary>A container builder of the build of <paramref name="version"/>, 0 or 1, cloned from a root whose test database pool every container<br/>
   /// shares: with the build's type map, and as a build of version 0, the version it declares of this assembly's serialized data.</summary>
   protected IContainerBuilder ABuilderOfTheBuild(int version, ITypeMap? typeMap = null)
   {
      var builder = _root.CreateCloneContainerBuilder();
      builder.Registrar.Register(Singleton.For<ITypeMap>().Instance(typeMap ?? TheBuilds.TypeMapOf(version)));
      if(version == 0) builder.Registrar.OverrideSerializedDataVersionOfAssemblyContaining<Receipt>(version: 0);
      return builder;
   }

   ///<summary>Builds the container <paramref name="builder"/> composes, which the specification disposes.</summary>
   protected IDependencyInjectionContainer Built(IContainerBuilder builder)
   {
      var container = builder.Build();
      _containers.Add(container);
      return container;
   }

   ///<summary>The memory image of a start of the build of <paramref name="version"/>: a container whose memory image state store stores the<br/>
   /// build's receipt book in the domain database's tables, starting from a MemoryPack load cache in <paramref name="loadCache"/>, if given.</summary>
   protected IDependencyInjectionContainer AMemoryImageOfTheBuild(int version, DirectoryInfo? loadCache = null)
   {
      var builder = ABuilderOfTheBuild(version);
      TheDomainDatabase(builder.Registrar).TheMemoryImageStateStoresSqlLayer();
      builder.Registrar.MemoryImageStateStore(store => (version == 0 ? store.Taggregate(dependencies => new ReceiptBookAsOfVersion0(dependencies))
                                                                     : store.Taggregate(dependencies => new ReceiptBook(dependencies)))
                                                 .StoredInTheDomainDatabase(rows =>
                                                  {
                                                     if(loadCache != null) rows.StartingFromAMemoryPackCache(loadCache);
                                                  }));
      builder.Registrar.LocalTessagingEngine(_ => {});
      var memoryImage = builder.Build();
      _containersWithAnEngine.Add(memoryImage);
      return memoryImage;
   }

   ///<summary>A container of the build of <paramref name="version"/>, 0 or 1, whose tevent store stores the build's receipt book, as its tevents,<br/>
   /// and whose document db stores receipts, in the domain database. Its tevent store runs the tevent migrations <paramref name="migrations"/><br/>
   /// gives at each use, if given.</summary>
   protected IDependencyInjectionContainer ATeventStoreAndADocumentDbOfTheBuild(int version, Func<IReadOnlyList<ITeventMigration>>? migrations = null)
   {
      var builder = ABuilderOfTheBuild(version);
      TheDomainDatabase(builder.Registrar).TheTeventStoresSqlLayer().TheDocumentDbsSqlLayer();
      builder.Registrar.TeventStoreForFlexibleTesting(migrations ?? (() => []),
                                                      store => _ = version == 0 ? store.Taggregate(dependencies => new ReceiptBookAsOfVersion0(dependencies))
                                                                                : store.Taggregate(dependencies => new ReceiptBook(dependencies)));
      builder.Registrar.DocumentDb();
      builder.Registrar.LocalTessagingEngine(_ => {});
      var container = builder.Build();
      _containersWithAnEngine.Add(container);
      return container;
   }

   ///<summary>Has <paramref name="memoryImage"/>, of the build of <paramref name="version"/>, store the receipt book with <see cref="TheReceipts"/>.</summary>
   protected void StoreTheBookIn(IDependencyInjectionContainer memoryImage, int version) =>
      memoryImage.ExecuteUnitOfWork(unitOfWork =>
      {
         var taggregates = unitOfWork.Resolve<ITaggregateStoreUpdater>();
         if(version == 0) ReceiptBookAsOfVersion0.Create(taggregates, TheBooksId, TheReceipts);
         else ReceiptBook.Create(taggregates, TheBooksId, TheReceipts);
      });

   ///<summary>The receipts of the book that <paramref name="memoryImage"/>, of the build of version 1, has.</summary>
   protected IReadOnlyList<Receipt> TheReceiptsIn(IDependencyInjectionContainer memoryImage) =>
      memoryImage.RootResolver.Resolve<ITaggregateStoreReader>().Get<ReceiptBook>(TheBooksId).Receipts;

   ///<summary>The receipts of the book that <paramref name="memoryImage"/>, of the build of version 0, has.</summary>
   protected IReadOnlyList<ReceiptAsOfVersion0> TheReceiptsAsOfVersion0In(IDependencyInjectionContainer memoryImage) =>
      memoryImage.RootResolver.Resolve<ITaggregateStoreReader>().Get<ReceiptBookAsOfVersion0>(TheBooksId).Receipts;

   ///<summary>Stops the engine of <paramref name="container"/>, a memory image or a tevent store and document db, and disposes it, as an<br/>
   /// application's process ends: once, however often it is called.</summary>
   protected async Task EndAsync(IDependencyInjectionContainer container)
   {
      if(!_containersWithAnEngine.Remove(container)) return;
      var engine = container.RootResolver.Resolve<ILocalTessagingEngine>();
      if(!engine.Stopped.IsCompleted) await engine.StopAsync();
      await container.DisposeAsync();
   }

   ///<summary>The migrator of the application's migration program, of the build of version 1: its container declares the domain database, the<br/>
   /// SQL layers of the stores the application's builds use, and the build's type map, as the program declares them.</summary>
   ///<param name="typeMap">The program's type map: the build's, unless given.</param>
   ///<param name="alsoDeclaring">What the program's container declares besides.</param>
   protected ISerializedDataMigrator TheMigrationProgramsMigrator(ITypeMap? typeMap = null, Action<IComponentRegistrar>? alsoDeclaring = null)
   {
      var builder = ABuilderOfTheBuild(TheBuilds.Version1, typeMap);
      TheDomainDatabase(builder.Registrar).TheTessagingSqlLayer().TheMemoryImageStateStoresSqlLayer();
      alsoDeclaring?.Invoke(builder.Registrar);
      return Built(builder).RootResolver.Resolve<ISerializedDataMigrator>();
   }

   ///<summary>The <see cref="InvalidOperationException"/> by which <paramref name="action"/> refuses what it is asked, as a container refuses a<br/>
   /// database and a migrator refuses to migrate one: null if it returns. Any other exception it throws fails the specification.</summary>
   protected static async Task<InvalidOperationException?> RefusalOfAsync(Func<Task> action)
   {
      try
      {
         await action();
         return null;
      }
      catch(InvalidOperationException refusal)
      {
         return refusal;
      }
   }

   ///<summary>The domain database, as another program reaches it.</summary>
   protected IReservedDatabase TheDatabaseAsAnotherProgramReachesIt => _root.RootResolver.Resolve<IDbPool>().DatabaseFor(DatabaseName);

   ///<summary>The snapshot the book's row stores, as another program reads it.</summary>
   protected string TheStoredSnapshot()
   {
      using var session = TheDatabaseAsAnotherProgramReachesIt.OpenASessionOfItsOwn();
      using var command = session.CreateCommand();
      command.CommandText = "SELECT Snapshot FROM MemoryImageStateStoreTaggregate";
      return (string)command.ExecuteScalar()!;
   }

   ///<summary>The tevents the tevent store's rows store, as another program reads them, in the order they were stored.</summary>
   protected IReadOnlyList<string> TheStoredTevents() => TheValuesStoredIn("SELECT Tevent FROM Tevent ORDER BY InsertionOrder");

   ///<summary>The documents the document db's rows store, as another program reads them.</summary>
   protected IReadOnlyList<string> TheStoredDocuments() => TheValuesStoredIn("SELECT Value FROM Store");

   IReadOnlyList<string> TheValuesStoredIn(string query)
   {
      using var session = TheDatabaseAsAnotherProgramReachesIt.OpenASessionOfItsOwn();
      using var command = session.CreateCommand();
      command.CommandText = query;
      using var reader = command.ExecuteReader();
      var values = new List<string>();
      while(reader.Read()) values.Add(reader.GetString(0));
      return values;
   }

   ///<summary>Declares the domain database the application's containers share.</summary>
   internal static IComponentRegistrar TheDomainDatabase(IComponentRegistrar registrar) => TestEnv.SqlLayer.DeclareDatabase(registrar, DatabaseName);

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var container in Enumerable.Reverse(_containersWithAnEngine.ToArray())) await EndAsync(container);
      foreach(var container in Enumerable.Reverse(_containers)) await container.DisposeAsync();
      await _root.DisposeAsync();
   }
}

///<summary>The SQL layers of the current test's persistence layer, for the domain database a container declares already.</summary>
static class CurrentTestsSqlLayers
{
   extension(IComponentRegistrar @this)
   {
      internal IComponentRegistrar TheMemoryImageStateStoresSqlLayer() => TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => @this.MsSqlMemoryImageStateStoreSqlLayer(),
         SqlLayer.MySql => @this.MySqlMemoryImageStateStoreSqlLayer(),
         SqlLayer.PgSql => @this.PgSqlMemoryImageStateStoreSqlLayer(),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };

      internal IComponentRegistrar TheTeventStoresSqlLayer() => TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => @this.MsSqlTeventStoreSqlLayer(),
         SqlLayer.MySql => @this.MySqlTeventStoreSqlLayer(),
         SqlLayer.PgSql => @this.PgSqlTeventStoreSqlLayer(),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };

      internal IComponentRegistrar TheDocumentDbsSqlLayer() => TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => @this.MsSqlDocumentDbSqlLayer(),
         SqlLayer.MySql => @this.MySqlDocumentDbSqlLayer(),
         SqlLayer.PgSql => @this.PgSqlDocumentDbSqlLayer(),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };

      internal IComponentRegistrar TheTessagingSqlLayer() => TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => @this.MsSqlTessagingSqlLayer(),
         SqlLayer.MySql => @this.MySqlTessagingSqlLayer(),
         SqlLayer.PgSql => @this.PgSqlTessagingSqlLayer(),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
   }
}
