using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Internals.Sql.PostgreSql.Schema;
using Compze.Internals.Sql.PostgreSql.Wiring;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.Teventive.TeventStore._internal.SqlLayer;
using Compze.Teventive.TeventStore.PostgreSql._private;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.PostgreSql.Wiring;
using Layer = Compze.Teventive.TeventStore.PostgreSql._private.PgSqlTeventStoreSqlLayer;

namespace Compze.Teventive.TeventStore.PostgreSql.Wiring;

///<summary>Registers the PostgreSQL backend for the tevent store.</summary>
public static class PgSqlTeventStoreRegistrar
{
   ///<summary>Contributes the tevent store's tables to the domain database's schema, and migrates the stored tevents in a migration of the<br/>
   /// database's serialized data.<br/>
   /// Declare the database first with <c>PgSqlDomainDatabaseRegistrar.PgSqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar PgSqlTeventStoreSqlLayer(this IComponentRegistrar registrar) =>
      registrar.PgSqlTypeIdInterner()
               .PgSqlSchemaContribution(Layer.SchemaCreationStatements)
               .Register(
         Singleton.For<PgSqlTeventStoreConnectionManager>()
                  .CreatedBy((IPgSqlConnectionPool sqlConnectionProvider) => new PgSqlTeventStoreConnectionManager(sqlConnectionProvider)),
         Singleton.For<ITeventStoreSqlLayer>()
                  .CreatedBy((PgSqlTeventStoreConnectionManager connectionManager, PgSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner) => new Layer(connectionManager, schemaManager, typeIdInterner)))
               .TeventTableMigration()
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy((TeventTableMigration tevents) => new PgSqlTeventStoreMigrator(tevents)));
}
