using Compze.Sql.Common._internal;
using Npgsql;
using Compze.DbPool.PostgreSql._private;
using Compze.DbPool.ServiceClient._internal;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.PostgreSql;

public static class PgSqlDbPoolRegistrar
{
   ///<summary>Has the pools of this container reserve PostgreSQL databases from the DbPool service this process finds at the address in the<br/>
   /// environment variable <c>COMPOSABLE_DBPOOL_SERVICE</c>, or on this machine when it isn't set.</summary>
   public static IComponentRegistrar PgSqlDbPoolSqlLayer(this IComponentRegistrar registrar)
   {
      //review-naming: PgSqlDbPoolSqlLayer names no SQL layer any more, since the service does what the layer did. Kept so that existing calls keep their meaning.
      return DbPoolServiceLenders.RegisterWith(registrar, SqlEngine.PostgreSql, PgSqlDriverPools.Clear, PgSqlSchemaSetUp.Run);
   }

   extension(IComponentRegistrar @this)
   {
      ///<summary>Reserves PostgreSQL databases for named domain database declarations in this root and its clones.
      /// Uses the default reservation length of <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar)"/>.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.PostgreSql.Wiring.PgSqlDomainDatabaseRegistrar.PgSqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar PgSqlTestDatabases(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool)
      {
         //review-naming: PgSqlTestDatabases selects the pool supplying named domain databases.
         return RegisterTestDatabases(@this, registrar => registrar.DbPool(), schemas);
      }

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use.</summary>
      ///<remarks>Call on the root before any named domain database declaration, such as <see cref="Compze.Sql.PostgreSql.Wiring.PgSqlDomainDatabaseRegistrar.PgSqlDomainDatabase(IComponentRegistrar, string)"/>.
      /// A later selection throws during registration. Dispose the root after its clones.</remarks>
      ///<param name="reservationLength">How long the pool reserves each database from its first use.</param>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar PgSqlTestDatabases(TimeSpan reservationLength, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         RegisterTestDatabases(@this, registrar => registrar.DbPool(reservationLength), schemas);

      ///<summary>Reserves databases for <paramref name="reservationLength"/> from their first use, from the DbPool service at <paramref name="service"/>,<br/>
      /// whatever <c>COMPOSABLE_DBPOOL_SERVICE</c> says, as <see cref="DbPoolRegistrar.DbPool(IComponentRegistrar, TimeSpan, DbPoolServiceAddress)"/> does.</summary>
      ///<remarks>Call on the root before any named domain database declaration. A later selection throws during registration. Dispose the root<br/>
      /// after its clones.</remarks>
      ///<param name="reservationLength">How long the pool reserves each database from its first use.</param>
      ///<param name="service">The DbPool service the pool reserves from.</param>
      ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does.</param>
      public IComponentRegistrar PgSqlTestDatabases(TimeSpan reservationLength, DbPoolServiceAddress service, TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool) =>
         RegisterTestDatabases(@this, registrar => registrar.DbPool(reservationLength, service), schemas);
   }

   static IComponentRegistrar RegisterTestDatabases(IComponentRegistrar registrar, Action<IComponentRegistrar> registerPool, TestDatabaseSchemas schemas) =>
      PooledDatabaseConnectionStrings.Register<NpgsqlConnection, DbPool>(registrar, registerPool,
                                                     pool => reservationName => pool.ConnectionStringFor(reservationName),
                                                     pool => (reservationName, cancellationToken) => pool.ConnectionStringForAsync(reservationName, cancellationToken),
                                                     declareSchemas: schemas == TestDatabaseSchemas.SetUpByThePool ? pool => pool.DeclareSchema : null)
                                     .PgSqlDbPoolSqlLayer();
}
