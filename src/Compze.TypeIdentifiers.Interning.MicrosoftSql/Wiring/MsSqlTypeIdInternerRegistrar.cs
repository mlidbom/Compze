using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.TypeIdentifiers.Interning.MicrosoftSql._private;
using Compze.TypeIdentifiers.Sql.Common._internal;
using Compze.TypeIdentifiers.Sql.MicrosoftSql._internal;
using Compze.TypeIdentifiers.Sql.MicrosoftSql.Wiring._internal;
using Microsoft.Data.SqlClient;

namespace Compze.TypeIdentifiers.Interning.MicrosoftSql.Wiring;

public static class MsSqlTypeIdInternerRegistrar
{
   ///<summary>Registers the type-id interner, <see cref="ITypeIdInterner"/>, on the SQL Server database that the registered<br/>
   /// <see cref="IMsSqlTypeIdInternerDatabase"/> opens connections to, unless an interner is registered already. It creates its tables<br/>
   /// there before it first uses them, where they don't exist yet.</summary>
   public static IComponentRegistrar MsSqlTypeIdInterner(this IComponentRegistrar registrar)
   {
      if(registrar.IsRegistered<ITypeIdInterner>())
         return registrar;

      return registrar.Register(Singleton.For<IMsSqlConnectionPool>()
                                         .CreatedBy((IMsSqlTypeIdInternerDatabase database) => IMsSqlConnectionPool.CreateInstance(new HostOpenedConnectionSource<SqlConnection, SqlConnectionStringBuilder>(database.OpenConnection, SqlConnection.ClearPool))))
                      .MsSqlSchemaContribution(MsSqlTypeIdInternerPersistence.SchemaCreationSql)
                      .Register(
         Singleton.For<ITypeIdInternerPersistence>()
                  .CreatedBy((IMsSqlConnectionPool connectionPool, MsSqlSqlLayerSchemaManager schemaManager, TimeProvider clock)
                                => new MsSqlTypeIdInternerPersistence(connectionPool, schemaManager, clock)),
         Singleton.For<ITypeIdInterner>()
                  .CreatedBy((ITypeIdInternerPersistence persistence, ITypeMap typeMap) => TypeIdInterner.For(persistence, typeMap)));
   }
}
