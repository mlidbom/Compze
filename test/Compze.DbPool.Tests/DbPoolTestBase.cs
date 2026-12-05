using System.Data.Common;
using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Compze.DbPool.Sqlite;
using Compze.DbPool.Tests.Infrastructure.Matrix;
using Compze.DbPool.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;

namespace Compze.DbPool.Tests;

public abstract class DbPoolTestBase : UniversalTestBase
{
   protected IDbPool Pool { get; } = CreatePool();
   protected override void DisposeInternal() => Pool.Dispose();

   ///<summary>A new pool of the SQL layer the specification runs on, created as a consumer creates one.</summary>
   protected static IDbPool CreatePool() => TestEnv.SqlLayer switch
   {
      SqlLayer.MsSql => IDbPool.MsSql(),
      SqlLayer.PgSql => IDbPool.PgSql(),
      SqlLayer.MySql => IDbPool.MySql(),
      SqlLayer.Sqlite => IDbPool.Sqlite(),
      SqlLayer.SqliteMemory => IDbPool.SqliteMemory(),
      _ => throw new ArgumentOutOfRangeException()
   };

   protected static void UseConnection(string reservationName, IDbPool pool, Action<DbConnection> func)
   {
      using var connection = CreateConnection(pool.ConnectionStringFor(reservationName));
      connection.Open();
      func(connection);
   }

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

   ///<summary>A connection, not yet open, of the ADO.NET provider's own connection type for the current <see cref="TestEnv.SqlLayer"/> —<br/>
   /// exactly what a <see cref="IDbPool"/> consumer does with the connection string the pool hands them.</summary>
   protected static DbConnection CreateConnection(string connectionString) => TestEnv.SqlLayer switch
   {
      SqlLayer.MsSql => new SqlConnection(connectionString),
      SqlLayer.PgSql => new NpgsqlConnection(connectionString),
      SqlLayer.MySql => new MySqlConnection(connectionString),
      SqlLayer.Sqlite or SqlLayer.SqliteMemory => new SqliteConnection(connectionString),
      _ => throw new ArgumentOutOfRangeException()
   };
}
