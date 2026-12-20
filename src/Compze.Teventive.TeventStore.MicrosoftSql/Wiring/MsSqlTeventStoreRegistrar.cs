using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Internals.Sql.MicrosoftSql.Schema;
using Compze.Internals.Sql.MicrosoftSql.Wiring;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.Teventive.TeventStore._internal.SqlLayer;
using Compze.Teventive.TeventStore.MicrosoftSql._private;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql.Wiring;
using Layer = Compze.Teventive.TeventStore.MicrosoftSql._private.MsSqlTeventStoreSqlLayer;

namespace Compze.Teventive.TeventStore.MicrosoftSql.Wiring;

///<summary>Registers the SQL Server backend for the tevent store.</summary>
public static class MsSqlTeventStoreRegistrar
{
   ///<summary>Contributes the tevent store's tables to the domain database's schema, and migrates the stored tevents in a migration of the<br/>
   /// database's serialized data.<br/>
   /// Declare the database first with <c>MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar MsSqlTeventStoreSqlLayer(this IComponentRegistrar registrar) =>
      registrar.MsSqlTypeIdInterner()
               .MsSqlSchemaContribution(Layer.SchemaCreationSql)
               .Register(
         Singleton.For<MsSqlTeventStoreConnectionManager>()
                  .CreatedBy((IMsSqlConnectionPool sqlConnectionProvider) => new MsSqlTeventStoreConnectionManager(sqlConnectionProvider)),
         Singleton.For<ITeventStoreSqlLayer>()
                  .CreatedBy((MsSqlTeventStoreConnectionManager connectionManager, MsSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner) => new Layer(connectionManager, schemaManager, typeIdInterner)))
               .TeventTableMigration()
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy((TeventTableMigration tevents) => new MsSqlTeventStoreMigrator(tevents)));
}
