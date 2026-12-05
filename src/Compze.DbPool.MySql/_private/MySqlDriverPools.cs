using MySqlConnector;

namespace Compze.DbPool.MySql._private;

///<summary>This process's pool of connections to a MySQL database, as the driver keeps it for the database's connection string.</summary>
static class MySqlDriverPools
{
   ///<summary>Closes the idle connections of the driver's pool for <paramref name="connectionString"/>, as a pool does with each database it returns.</summary>
   internal static void Clear(string connectionString)
   {
      using var connection = new MySqlConnection(connectionString);
      MySqlConnection.ClearPool(connection);
   }
}
