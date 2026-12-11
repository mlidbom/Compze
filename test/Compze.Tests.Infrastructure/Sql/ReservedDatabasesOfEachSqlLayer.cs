using System.Data.Common;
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
public static class ReservedDatabasesOfEachSqlLayer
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
      public IReservedDatabase WithSessionsOfTheirOwn() =>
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

      ///<summary>Opens a connection whose session nothing else uses: see <see cref="WithSessionsOfTheirOwn"/>.</summary>
      public DbConnection OpenASessionOfItsOwn() => @this.WithSessionsOfTheirOwn().OpenConnection();

      ///<summary><see cref="OpenASessionOfItsOwn"/>, for a caller that awaits it.</summary>
      public Task<DbConnection> OpenASessionOfItsOwnAsync() => @this.WithSessionsOfTheirOwn().OpenConnectionAsync();

      ///<summary>The database's name and its server's, as a connection to it names them, such as <c>Orders on server DBSERVER1</c>: as Compze's<br/>
      /// refusal of a lock in the database names the database.</summary>
      public string NameOnItsServer()
      {
         using var session = @this.OpenASessionOfItsOwn();
         return $"{session.Database} on server {session.DataSource}";
      }
   }
}
