using Compze.Sql.MySql._internal;
using MySqlConnector;

namespace Compze.DbPool.MySql._private;

///<summary>This process's pools of connections to a MySQL database: MySqlConnector's, and those Compze opens with automatic enlistment<br/>
/// disabled, including pools Compze registered for operations that commit on their own.</summary>
static class MySqlDriverPools
{
   ///<summary>Closes the idle connections of every pool for <paramref name="connectionString"/>, as a pool does with each database it returns.</summary>
   internal static void Clear(string connectionString)
   {
      using var connection = new MySqlConnection(connectionString);
      MySqlConnection.ClearPool(connection);
      IMySqlConnectionPool.CreateInstance(connectionString).ClearPools();
   }
}
