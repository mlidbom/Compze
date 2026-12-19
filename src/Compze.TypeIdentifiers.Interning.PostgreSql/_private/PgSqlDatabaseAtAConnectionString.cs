using Npgsql;

namespace Compze.TypeIdentifiers.Interning.PostgreSql._private;

sealed class PgSqlDatabaseAtAConnectionString : IPgSqlTypeIdInternerDatabase
{
   readonly string _connectionString;

   internal PgSqlDatabaseAtAConnectionString(string connectionString) => _connectionString = connectionString;

   public NpgsqlConnection OpenConnection(Action<NpgsqlConnectionStringBuilder> itsSettings)
   {
      var settings = new NpgsqlConnectionStringBuilder(_connectionString);
      itsSettings(settings);
      var connection = new NpgsqlConnection(settings.ConnectionString);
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
