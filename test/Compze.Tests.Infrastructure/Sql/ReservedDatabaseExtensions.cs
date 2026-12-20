using System.Data.Common;
using System.Globalization;
using Compze.DbPool;
using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>What a specification does with a database its DbPool holds, whatever the SQL layer's driver: gives its connections the driver's<br/>
/// settings, and opens sessions of their own on it, beside the code it specifies.</summary>
public static class ReservedDatabaseExtensions
{
   extension(IReservedDatabase @this)
   {
      ///<summary>The same database, whose connections open with the settings of its driver's: <paramref name="sqlServer"/>,<br/>
      /// <paramref name="postgreSql"/> or <paramref name="mySql"/>, set by its package's <c>WithConnectionSettings</c>.</summary>
      public IReservedDatabase WithConnectionSettings(Action<SqlConnectionStringBuilder> sqlServer, Action<NpgsqlConnectionStringBuilder> postgreSql, Action<MySqlConnectionStringBuilder> mySql) => @this switch
      {
         IReservedDatabase<SqlConnection> database => database.WithConnectionSettings(sqlServer),
         IReservedDatabase<NpgsqlConnection> database => database.WithConnectionSettings(postgreSql),
         IReservedDatabase<MySqlConnection> database => database.WithConnectionSettings(mySql),
         _ => throw new InvalidOperationException($"{@this} is no database of a SQL layer's.")
      };

      ///<summary>The same database, whose connections each have a session of their own: unpooled, so that disposing one ends its session, and<br/>
      /// enlisting in no transaction.</summary>
      public IReservedDatabase WithIndependentSessions() =>
         @this.WithConnectionSettings(sqlServer: it =>
                                      {
                                         it.Pooling = false;
                                         it.Enlist = false;
                                      },
                                      postgreSql: it =>
                                      {
                                         it.Pooling = false;
                                         it.Enlist = false;
                                      },
                                      mySql: it =>
                                      {
                                         it.Pooling = false;
                                         it.AutoEnlist = false;
                                      });

      ///<summary>Reserves the database now, as its first connection would, by opening one and closing it: so that the pool has emptied it<br/>
      /// before the code a specification specifies first uses it.</summary>
      public void Reserve() => @this.OpenConnection().Dispose();

      ///<summary>Opens a connection whose session nothing else uses: see <see cref="WithIndependentSessions"/>.</summary>
      public DbConnection OpenIndependentSession() => @this.WithIndependentSessions().OpenConnection();

      ///<summary><see cref="OpenIndependentSession"/>, for a caller that awaits it.</summary>
      public Task<DbConnection> OpenIndependentSessionAsync() => @this.WithIndependentSessions().OpenConnectionAsync();

      ///<summary>The database's name and its server's, as a connection to it names them, such as <c>Orders on server DBSERVER1</c>: as Compze's<br/>
      /// rejection of a lock request in the database names the database.</summary>
      public string GetDatabaseDescription()
      {
         using var session = @this.OpenIndependentSession();
         return $"{session.Database} on server {session.DataSource}";
      }

      ///<summary>How many rows the database's one table whose name ends in <c>_</c> and <paramref name="tableSuffix"/> holds, whatever its<br/>
      /// prefix: such as an endpoint's inbox table, with <c>InboxTessages</c>, which the testing host prefixes as it likes.</summary>
      public long CountRowsByTableSuffix(string tableSuffix)
      {
         using var session = @this.OpenIndependentSession();
         var table = GetTableBySuffix(session, tableSuffix);
         using var command = session.CreateCommand();
         command.CommandText = $"SELECT COUNT(*) FROM {table}";
         return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
      }
   }

   static string GetTableBySuffix(DbConnection session, string tableSuffix)
   {
      using var command = session.CreateCommand();
      command.CommandText = session switch
      {
         SqlConnection => "SELECT name FROM sys.tables WHERE name LIKE @Pattern",
         NpgsqlConnection => "SELECT table_name FROM information_schema.tables WHERE table_schema = current_schema() AND UPPER(table_name) LIKE @Pattern",
         MySqlConnection => "SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND UPPER(TABLE_NAME) LIKE @Pattern",
         _ => throw new InvalidOperationException($"{session} is no connection of a SQL layer's.")
      };
      var pattern = command.CreateParameter();
      pattern.ParameterName = "Pattern";
      pattern.Value = session is SqlConnection ? $"%[_]{tableSuffix}" : $"%\\_{tableSuffix.ToUpperInvariant()}";
      command.Parameters.Add(pattern);
      var tables = new List<string>();
      using(var reader = command.ExecuteReader())
         while(reader.Read()) tables.Add(reader.GetString(0));
      return tables.Single();
   }
}
