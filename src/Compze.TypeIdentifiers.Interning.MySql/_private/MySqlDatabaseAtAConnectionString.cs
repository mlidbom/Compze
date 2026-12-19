using MySqlConnector;

namespace Compze.TypeIdentifiers.Interning.MySql._private;

sealed class MySqlDatabaseAtAConnectionString : IMySqlTypeIdInternerDatabase
{
   readonly string _connectionString;

   internal MySqlDatabaseAtAConnectionString(string connectionString) => _connectionString = connectionString;

   public MySqlConnection OpenConnection(Action<MySqlConnectionStringBuilder> itsSettings)
   {
      var settings = new MySqlConnectionStringBuilder(_connectionString);
      itsSettings(settings);
      var connection = new MySqlConnection(settings.ConnectionString);
      try
      {
         connection.Open();
         return connection;
      }
      catch
      {
         connection.Dispose();
         throw;
      }
   }
}
