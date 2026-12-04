using Compze.Sql.Common._internal;
using Microsoft.Data.SqlClient;
using Compze.DbPool.MicrosoftSql._private;
using Compze.DbPool.ServiceClient._internal;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.MicrosoftSql;

public static class MicrosoftSqlDbPoolRegistrar
{
   ///<summary>Has the pools of this container reserve SQL Server databases from the DbPool service the test project's build property<br/>
   /// <c>CompzeDbPoolService</c> names, such as <c>threadripper:7531</c>, else the environment variable <c>COMPOSABLE_DBPOOL_SERVICE</c>, else the<br/>
   /// one on this machine.</summary>
   public static IComponentRegistrar MsSqlDbPoolSqlLayer(this IComponentRegistrar registrar)
   {
      //review-naming: MsSqlDbPoolSqlLayer names no SQL layer any more, since the service does what the layer did. Kept so that existing calls keep their meaning.
      return DbPoolServiceLenders.RegisterWith(registrar, SqlEngine.MicrosoftSql, MsSqlDriverPools.Clear);
   }

   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves SQL Server databases for named domain database declarations in this root and its clones.
      /// Uses the default reservation length of <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar)"/>.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MicrosoftSql.Wiring.MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      public IComponentRegistrar MsSqlTestDatabases()
      {
         //review-naming: MsSqlTestDatabases selects the pool supplying named domain databases.
         return RegisterTestDatabases(@this, registrar => registrar.DbPool());
      }

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.MicrosoftSql.Wiring.MsSqlDomainDatabaseRegistrar.MsSqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      public IComponentRegistrar MsSqlTestDatabases(TimeSpan reservationLength) =>
         RegisterTestDatabases(@this, registrar => registrar.DbPool(reservationLength));
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, Action<IComponentRegistrar> registerPool) =>
      PooledDatabaseConnectionStrings.Register<SqlConnection, DbPool>(registrar, registerPool,
                                                     pool => reservationName => pool.ConnectionStringFor(reservationName),
                                                     pool => (reservationName, cancellationToken) => pool.ConnectionStringForAsync(reservationName, cancellationToken))
                                     .MsSqlDbPoolSqlLayer();
}
