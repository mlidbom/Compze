using Compze.Sql.Common._internal;
using Microsoft.Data.SqlClient;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.MicrosoftSql;

public static class MicrosoftSqlDbPoolRegistrar
{
   public static IComponentRegistrar MsSqlDbPoolSqlLayer(this IComponentRegistrar registrar) =>
      MicrosoftSql._private.MsSqlDbPoolSqlLayer.RegisterWith(registrar);

   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves SQL Server databases for named domain database declarations in this root and its clones.
      /// Uses the default reservation length of <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar)"/>.</summary>
      public IComponentRegistrar MsSqlTestDatabases()
      {
         //review-naming: MsSqlTestDatabases selects the pool supplying named domain databases.
         return RegisterTestDatabases(@this, registrar => registrar.DbPool());
      }

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use. Dispose the root after its clones.</summary>
      public IComponentRegistrar MsSqlTestDatabases(TimeSpan reservationLength) =>
         RegisterTestDatabases(@this, registrar => registrar.DbPool(reservationLength));
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, Action<IComponentRegistrar> registerPool) =>
      PooledDatabaseConnectionStrings.Register<SqlConnection, DbPool>(registrar, registerPool, pool => pool.ConnectionStringFor)
                                     .MsSqlDbPoolSqlLayer();
}
