using System.Diagnostics;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Autofac;
using Compze.DependencyInjection.Microsoft;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Compze.Sql.MicrosoftSql.Testing;
using Compze.Internals.Sql.MicrosoftSql.Wiring;
using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Sql.MySql.Testing;
using Compze.Internals.Sql.MySql.Wiring;
using Compze.Sql.MySql.Wiring;
using Compze.Internals.Sql.PostgreSql.Connections;
using Compze.Sql.PostgreSql.Testing;
using Compze.Internals.Sql.PostgreSql.Wiring;
using Compze.Sql.PostgreSql.Wiring;

namespace Compze.Sql.InternalSpecifications.TestInfrastructure;

///<summary>A domain database on the sql layer the current test runs on, in a container of its own: what a specification needs to run<br/>
/// the same SQL on every sql layer, through the layer's connection pool, or to resolve the pool and ask in the layer's own words.</summary>
///<remarks>The database is a test database the sql layer's testing package reserves from a DbPool: <see cref="MsSqlTestDatabasesRegistrar"/>,<br/>
/// <see cref="MySqlTestDatabasesRegistrar"/> or <see cref="PgSqlTestDatabasesRegistrar"/>.</remarks>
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
      var builder = NewContainerBuilder();
      _ = EachSqlLayerTheoryAttribute.SqlLayer switch
      {
         SqlLayer.MsSql => builder.Registrar.MsSqlTestDatabases().MsSqlDomainDatabase(databaseName),
         SqlLayer.MySql => builder.Registrar.MySqlTestDatabases().MySqlDomainDatabase(databaseName),
         SqlLayer.PgSql => builder.Registrar.PgSqlTestDatabases().PgSqlDomainDatabase(databaseName),
         _              => throw new UnreachableException($"{EachSqlLayerTheoryAttribute.SqlLayer} is not a {nameof(SqlLayer)}.")
      };
      if(withItsProcessLocks)
         _ = EachSqlLayerTheoryAttribute.SqlLayer switch
         {
            SqlLayer.MsSql => builder.Registrar.MsSqlDatabaseProcessLocks(),
            SqlLayer.MySql => builder.Registrar.MySqlDatabaseProcessLocks(),
            SqlLayer.PgSql => builder.Registrar.PgSqlDatabaseProcessLocks(),
            _              => throw new UnreachableException($"{EachSqlLayerTheoryAttribute.SqlLayer} is not a {nameof(SqlLayer)}.")
         };
      return new DomainDatabaseOnTheCurrentSqlLayer(builder.Build(), databaseName);
   }

   static IContainerBuilder NewContainerBuilder() => EachSqlLayerTheoryAttribute.Container switch
   {
      TestInfrastructure.Container.Microsoft => new MicrosoftContainerBuilder(),
      TestInfrastructure.Container.Autofac   => new AutofacContainerBuilder(),
      _                                      => throw new UnreachableException($"{EachSqlLayerTheoryAttribute.Container} is not a {nameof(TestInfrastructure.Container)}.")
   };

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
      EachSqlLayerTheoryAttribute.SqlLayer switch
      {
         SqlLayer.MsSql => Container.Resolve<IMsSqlConnectionPool>().ExecuteNonQuery(commandText),
         SqlLayer.MySql => Container.Resolve<IMySqlConnectionPool>().ExecuteNonQuery(commandText),
         SqlLayer.PgSql => Container.Resolve<IPgSqlConnectionPool>().ExecuteNonQuery(commandText),
         _              => throw new UnreachableException($"{EachSqlLayerTheoryAttribute.SqlLayer} is not a {nameof(SqlLayer)}.")
      };

   ///<summary>As <see cref="ExecuteNonQuery"/>, returning the first column of the first row.</summary>
   internal object? ExecuteScalar(string commandText) =>
      EachSqlLayerTheoryAttribute.SqlLayer switch
      {
         SqlLayer.MsSql => Container.Resolve<IMsSqlConnectionPool>().ExecuteScalar(commandText),
         SqlLayer.MySql => Container.Resolve<IMySqlConnectionPool>().ExecuteScalar(commandText),
         SqlLayer.PgSql => Container.Resolve<IPgSqlConnectionPool>().ExecuteScalar(commandText),
         _              => throw new UnreachableException($"{EachSqlLayerTheoryAttribute.SqlLayer} is not a {nameof(SqlLayer)}.")
      };

   public ValueTask DisposeAsync() => Container.DisposeAsync();
}
