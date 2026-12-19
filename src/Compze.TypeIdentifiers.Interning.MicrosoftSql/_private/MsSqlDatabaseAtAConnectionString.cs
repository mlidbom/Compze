using Microsoft.Data.SqlClient;

namespace Compze.TypeIdentifiers.Interning.MicrosoftSql._private;

sealed class MsSqlDatabaseAtAConnectionString : IMsSqlTypeIdInternerDatabase
{
   readonly string _connectionString;

   internal MsSqlDatabaseAtAConnectionString(string connectionString) => _connectionString = connectionString;

   public SqlConnection OpenConnection(Action<SqlConnectionStringBuilder> itsSettings)
   {
      var settings = new SqlConnectionStringBuilder(_connectionString);
      itsSettings(settings);
      var connection = new SqlConnection(settings.ConnectionString);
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
