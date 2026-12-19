using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MicrosoftSql.Wiring._internal;
using Compze.Sql.MySql._internal;
using Compze.Sql.MySql.Wiring;
using Compze.Sql.MySql.Wiring._internal;
using Compze.Sql.PostgreSql._internal;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Sql.PostgreSql.Wiring._internal;
using System.Diagnostics;

namespace Compze.Sql.InternalSpecifications;

///<summary>A domain database on the sql layer the current test runs on, in a container of its own: what a specification needs to run<br/>
/// the same SQL on every sql layer, through the layer's connection pool, or to resolve the pool and ask in the layer's own words.</summary>
sealed class DomainDatabaseOnTheCurrentSqlLayer : IAsyncDisposable
{
   readonly string _databaseName;

   DomainDatabaseOnTheCurrentSqlLayer(IDependencyInjectionContainer container, string databaseName)
   {
      Container = container;
      _databaseName = databaseName;
   }

   ///<summary>The domain database <paramref name="databaseName"/> on the sql layer the current test runs on.</summary>
   internal static DomainDatabaseOnTheCurrentSqlLayer Named(string databaseName) => Named(databaseName, withItsProcessLocks: false);

   ///<summary>The domain database <paramref name="databaseName"/> on the sql layer the current test runs on, whose container resolves its<br/>
   /// <see cref="IDatabaseProcessLocks"/>.</summary>
   internal static DomainDatabaseOnTheCurrentSqlLayer WithItsProcessLocksNamed(string databaseName) => Named(databaseName, withItsProcessLocks: true);

   static DomainDatabaseOnTheCurrentSqlLayer Named(string databaseName, bool withItsProcessLocks)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      _ = TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => builder.Registrar.MsSqlDomainDatabase(databaseName),
         SqlLayer.MySql => builder.Registrar.MySqlDomainDatabase(databaseName),
         SqlLayer.PgSql => builder.Registrar.PgSqlDomainDatabase(databaseName),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
      if(withItsProcessLocks)
         _ = TestEnv.SqlLayer switch
         {
            SqlLayer.MsSql => builder.Registrar.MsSqlDatabaseProcessLocks(),
            SqlLayer.MySql => builder.Registrar.MySqlDatabaseProcessLocks(),
            SqlLayer.PgSql => builder.Registrar.PgSqlDatabaseProcessLocks(),
            _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
         };
      return new DomainDatabaseOnTheCurrentSqlLayer(builder.Build(), databaseName);
   }

   ///<summary>The container holding the database, which resolves the sql layer's connection pool, such as <see cref="IPgSqlConnectionPool"/>.</summary>
   internal IDependencyInjectionContainer Container { get; }

   ///<summary>The database the container's test database pool holds for it, as the pool gives it.</summary>
   internal IReservedDatabase ReservedDatabase => Container.Resolve<IDbPool>().DatabaseFor(_databaseName);

   ///<summary>The name the database server knows the database by: the name of the database that the test database pool holds for it.</summary>
   internal async Task<string> NameOnTheServerAsync()
   {
      await using var connection = await ReservedDatabase.OpenConnectionAsync(CancellationToken.None);
      return connection.Database;
   }

   ///<summary>Runs <paramref name="commandText"/> on a connection from the sql layer's connection pool: the ambient transaction's, if there is one.</summary>
   internal int ExecuteNonQuery(string commandText) =>
      TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => Container.Resolve<IMsSqlConnectionPool>().ExecuteNonQuery(commandText),
         SqlLayer.MySql => Container.Resolve<IMySqlConnectionPool>().ExecuteNonQuery(commandText),
         SqlLayer.PgSql => Container.Resolve<IPgSqlConnectionPool>().ExecuteNonQuery(commandText),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };

   ///<summary>As <see cref="ExecuteNonQuery"/>, returning the first column of the first row.</summary>
   internal object? ExecuteScalar(string commandText) =>
      TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => Container.Resolve<IMsSqlConnectionPool>().ExecuteScalar(commandText),
         SqlLayer.MySql => Container.Resolve<IMySqlConnectionPool>().ExecuteScalar(commandText),
         SqlLayer.PgSql => Container.Resolve<IPgSqlConnectionPool>().ExecuteScalar(commandText),
         _              => throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.")
      };

   public ValueTask DisposeAsync() => Container.DisposeAsync();
}
