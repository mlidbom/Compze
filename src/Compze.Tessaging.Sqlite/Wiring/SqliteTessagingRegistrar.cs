using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.Sqlite._internal;
using Compze.Sql.Sqlite.Wiring;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging._internal.SqlLayer;
using Compze.TypeIdentifiers.Interning;
using Compze.TypeIdentifiers.Interning.Sqlite.Wiring;
using Compze.Sql.Sqlite.Wiring._internal;
using Compze.Tessaging.Sqlite._private;

namespace Compze.Tessaging.Sqlite.Wiring;

public static class SqliteTessagingRegistrar
{
   extension(ExactlyOnceEndpointBuilder @this)
   {
      ///<summary>Declares the domain database this endpoint joins: sqlite, in <paramref name="databaseFile"/> — filling the<br/>
      /// exactly-once endpoint's one domain-database parameter with the whole engine pairing: the connection pool, and Tessaging's<br/>
      /// sqlite sql layers with the type-id interner they share. The peer registry's and the type-id interner's databases are files<br/>
      /// beside it: Accounts.PeerRegistry.sqlite and Accounts.TypeIdInterner.sqlite beside Accounts.sqlite. They belong to the<br/>
      /// database: back them up, move them and delete them together with its file.</summary>
      public ExactlyOnceEndpointBuilder SqliteDomainDatabase(FileInfo databaseFile)
      {
         //review-naming: SqliteDomainDatabase(FileInfo), beside SqliteDomainDatabase(string), as on the registrar.
         return @this.ConfigurePersistence(registrar => registrar.SqliteDomainDatabase(databaseFile)
                                                                 .SqliteTessagingSqlLayer());
      }

      ///<summary>Declares the domain database this endpoint joins: sqlite, reached through <paramref name="connectionStringName"/> —<br/>
      /// filling the exactly-once endpoint's one domain-database parameter with the whole engine pairing: the connection pool,<br/>
      /// and Tessaging's sqlite sql layers with the type-id interner they share. The peer registry's and the type-id interner's<br/>
      /// databases are reached through the connection string names derived from it: Accounts.PeerRegistry and<br/>
      /// Accounts.TypeIdInterner for Accounts.</summary>
      public ExactlyOnceEndpointBuilder SqliteDomainDatabase(string connectionStringName) =>
         @this.ConfigurePersistence(registrar => registrar.SqliteDomainDatabase(connectionStringName)
                                                          .SqliteTessagingSqlLayer());
   }

   ///<summary>Wires Tessaging's sqlite sql layers, and the type-id interner they share, for the SQLite domain database the container<br/>
   /// declares. The peer registry's tables live in an auxiliary database of its own: Accounts.PeerRegistry.sqlite beside<br/>
   /// Accounts.sqlite, or the connection string named Accounts.PeerRegistry for a domain database declared by the connection string<br/>
   /// name Accounts. Its own database gives the peer registry its own write gate, which is what lets an advertisement recording<br/>
   /// commit while a domain transaction is open — see <see cref="ISqlitePeerRegistryConnectionPool"/>.</summary>
   public static IComponentRegistrar SqliteTessagingSqlLayer(this IComponentRegistrar registrar)
   {
      //review-naming: SqliteTessagingSqlLayer(), now without the SqliteDomainDatabase it took, as MsSqlTessagingSqlLayer() is.
      return registrar.SqliteTypeIdInterner()
                      .SqliteDatabaseProcessLocks()
                      .SqliteSchemaContribution((EndpointTableSet tables) => SqliteInboxSqlLayer.SchemaCreationSql(tables))
                      .SqliteSchemaContribution((EndpointTableSet tables) => SqliteOutboxSqlLayer.SchemaCreationSql(tables))
                      .SqliteSchemaContribution(SqliteEndpointCatalogSqlLayer.SchemaCreationSql)
                      .CreateTheSchemaManagerAsTheEndpointIsBuilt<SqliteSqlLayerSchemaManager>()
                      .SqliteAuxiliaryDatabaseConnectionPool<ISqlitePeerRegistryConnectionPool>(ISqlitePeerRegistryConnectionPool.AuxiliaryDatabaseName,
                                                                                                 getConnectionString => new ISqlitePeerRegistryConnectionPool.Pool(getConnectionString))
                      .Register(
                          Singleton.For<ITessagingSqlLayer.IEndpointCatalogSqlLayer>()
                                   .CreatedBy((ISqliteConnectionPool endpointSqlConnection, SqliteSqlLayerSchemaManager schemaManager, IDatabaseProcessLocks processLocks) => new SqliteEndpointCatalogSqlLayer(endpointSqlConnection, schemaManager, processLocks)),
                          Singleton.For<ITessagingSqlLayer.IOutboxSqlLayer>()
                                   .CreatedBy((ISqliteConnectionPool endpointSqlConnection, SqliteSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) => new SqliteOutboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, tables)),
                          Singleton.For<ITessagingSqlLayer.IInboxSqlLayer>()
                                   .CreatedBy((ISqliteConnectionPool endpointSqlConnection, SqliteSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) => new SqliteInboxSqlLayer(endpointSqlConnection, schemaManager, typeIdInterner, tables)),
                          Singleton.For<ITessagingSqlLayer.IPeerRegistrySqlLayer>()
                                   .CreatedBy((ISqlitePeerRegistryConnectionPool peerRegistryConnectionPool, EndpointTableSet tables) =>
                                                 new SqlitePeerRegistrySqlLayer(peerRegistryConnectionPool,
                                                                                new SqliteSqlLayerSchemaManager(peerRegistryConnectionPool, [SqlitePeerRegistrySqlLayer.SchemaCreationSql(tables)]),
                                                                                tables)));
   }
}
