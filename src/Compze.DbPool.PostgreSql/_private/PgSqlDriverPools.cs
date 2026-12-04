using Compze.Sql.PostgreSql._internal;
using Npgsql;

namespace Compze.DbPool.PostgreSql._private;

///<summary>This process's pools of connections to a PostgreSQL database: Npgsql's, and those Compze opens with automatic enlistment disabled,<br/>
/// including pools Compze registered for operations that commit on their own.</summary>
static class PgSqlDriverPools
{
   ///<summary>Closes the idle connections of every pool for <paramref name="connectionString"/>, as a pool does with each database it returns.</summary>
   internal static void Clear(string connectionString)
   {
      using var connection = new NpgsqlConnection(connectionString);
      NpgsqlConnection.ClearPool(connection);
      IPgSqlConnectionPool.CreateInstance(connectionString).ClearPools();
   }
}
