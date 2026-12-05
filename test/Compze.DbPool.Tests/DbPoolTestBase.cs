using System.Data.Common;
using Compze.DependencyInjection;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tests.Infrastructure;
using Compze.DependencyInjection.Abstractions;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;

namespace Compze.DbPool.Tests;

public abstract class DbPoolTestBase : UniversalTestBase
{
   protected IDbPool Pool  { get; }
   protected override void DisposeInternal() => Pool.Dispose();
   readonly IDependencyInjectionContainer _container;

   protected DbPoolTestBase()
   {
      _container = CreateContainer();
      Pool = ResolvePool();
   }

#pragma warning disable CA2000// We are passing this disposable into a constructor of an object we don't own
   protected static IDependencyInjectionContainer CreateContainer() => TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                     ._mutate(it => it.Registrar
                                                                                     .CurrentTestsDbPoolIfNotCloneContainer())
                                                                     .Build();
#pragma warning restore CA2000// We are passing this disposable into a constructor of an object we don't own

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   protected IDbPool ResolvePool() =>
      _container.Resolve<IDbPool>();

   protected static void UseConnection(string reservationName, IDbPool pool, Action<DbConnection> func)
   {
      using var connection = CreateConnection(pool.ConnectionStringFor(reservationName));
      connection.Open();
      func(connection);
   }

   ///<summary>Opens the ADO.NET provider's own connection type for the current <see cref="TestEnv.SqlLayer"/> — exactly what a<br/>
   /// <see cref="IDbPool"/> consumer does with the connection string the pool hands them.</summary>
   ///<summary>A connection, not yet open, to the database this pool holds for <paramref name="reservationName"/>, that the provider opens<br/>
   /// as a physical connection of its own and closes as it is disposed: nothing else ever uses it, nor does its pool keep it.</summary>
   protected DbConnection CreateConnectionOutsideTheProvidersPool(string reservationName) =>
      CreateConnection(new DbConnectionStringBuilder { ConnectionString = Pool.ConnectionStringFor(reservationName), ["Pooling"] = false }.ConnectionString);

   ///<summary>Runs <paramref name="commands"/> synchronous commands on <paramref name="connection"/>, one after the other, each selecting<br/>
   /// <c>'synchronously'</c>, and returns their results.</summary>
   protected static IReadOnlyList<object?> ResultsOfSynchronousCommandsOneAfterTheOther(DbConnection connection, int commands) =>
      [..Enumerable.Range(0, commands).Select(_ =>
      {
         using var command = connection.CreateCommand();
         command.CommandText = "select 'synchronously'";
         return command.ExecuteScalar();
      })];

   protected static DbConnection CreateConnection(string connectionString) => TestEnv.SqlLayer switch
   {
      SqlLayer.MsSql => new SqlConnection(connectionString),
      SqlLayer.PgSql => new NpgsqlConnection(connectionString),
      SqlLayer.MySql => new MySqlConnection(connectionString),
      SqlLayer.Sqlite or SqlLayer.SqliteMemory => new SqliteConnection(connectionString),
      _ => throw new ArgumentOutOfRangeException()
   };
}
