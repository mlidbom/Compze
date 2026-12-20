using Compze.Internals.Sql.SerializedData;
using Compze.Internals.Sql.SerializedData.Wiring;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.Sql.MySql.Schema;
using Compze.Internals.Sql.MySql.Wiring;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.Teventive.TeventStore.MySql._private;
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Internals.TypeIdentifiers.Interning.MySql.Wiring;
using Layer = Compze.Teventive.TeventStore.MySql._private.MySqlTeventStoreSqlLayer;

namespace Compze.Teventive.TeventStore.MySql.Wiring;

///<summary>Registers the MySQL backend for the tevent store.</summary>
public static class MySqlTeventStoreRegistrar
{
   ///<summary>Contributes the tevent store's tables to the domain database's schema.<br/>
   /// Declare the database first with <c>MySqlDomainDatabaseRegistrar.MySqlDomainDatabase</c>.<br/>
   /// Registers the database's <see cref="ITypeIdInterner"/> unless one is already registered.</summary>
   public static IComponentRegistrar MySqlTeventStoreSqlLayer(this IComponentRegistrar registrar) =>
      registrar.MySqlTypeIdInterner()
               .MySqlSchemaContribution(Layer.SchemaCreationSql)
               .Register(
         Singleton.For<MySqlTeventStoreConnectionManager>()
                  .CreatedBy((IMySqlConnectionPool sqlConnectionProvider) => new MySqlTeventStoreConnectionManager(sqlConnectionProvider)),
         Singleton.For<ITeventStoreSqlLayer>()
                  .CreatedBy((MySqlTeventStoreConnectionManager connectionManager, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner) => new Layer(connectionManager, schemaManager, typeIdInterner)))
               .SerializedDataStore(Singleton.ForSet<ISerializedDataStoreMigrator>().CreatedBy(() => new MySqlTeventStoreMigrator()));
}
