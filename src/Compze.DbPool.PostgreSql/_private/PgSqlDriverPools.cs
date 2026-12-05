using Npgsql;

namespace Compze.DbPool.PostgreSql._private;

///<summary>This process's pool of connections to a PostgreSQL database, as the driver keeps it for the database's connection string.</summary>
static class PgSqlDriverPools
{
   ///<summary>Closes the idle connections of the driver's pool for <paramref name="connectionString"/>, as a pool does with each database it returns.</summary>
   internal static void Clear(string connectionString)
   {
      using var connection = new NpgsqlConnection(connectionString);
      NpgsqlConnection.ClearPool(connection);
   }
}
