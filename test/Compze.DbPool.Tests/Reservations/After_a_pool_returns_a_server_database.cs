using System.Data.Common;
using System.Globalization;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Xunit;

namespace Compze.DbPool.Tests.Reservations;

public class After_a_pool_returns_a_server_database : DbPoolTestBase
{
   [PCT] public async Task the_server_has_no_connection_left_from_its_borrower()
   {
      if(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory) Assert.Skip("SQLite has no database server.");

      using var observer = CreateConnection(await Pool.ConnectionStringForAsync("observes the other pool's connections"));
      await observer.OpenAsync(TestContext.Current.CancellationToken);
      await using var container = CreateContainer();
      var returningPool = container.Resolve<IDbPool>();
      using var borrower = CreateConnection(await returningPool.ConnectionStringForAsync("returned to the pool"));
      var database = borrower.Database;
      var borrowersConnection = OpenAndReturnConnection(borrower);
      ConnectionsTo(database, observer).Must().Contain(borrowersConnection);

      returningPool.Dispose();

      //The driver closes the socket on return. Give the server time to observe the disconnect.
      await borrowersConnection.PollAwaitAsync(it => !ConnectionsTo(database, observer).Contains(it),
                                               cancellationToken: TestContext.Current.CancellationToken,
                                               pollInterval: PollingInterval.Milliseconds(20), timeout: WaitTimeout.Seconds(5));
   }

   static string OpenAndReturnConnection(DbConnection borrower)
   {
      borrower.Open();
      using var command = borrower.CreateCommand();
      command.CommandText = TestEnv.SqlLayer switch
      {
         SqlLayer.PgSql => "SELECT pg_backend_pid()",
         SqlLayer.MySql => "SELECT CONNECTION_ID()",
         SqlLayer.MsSql => "SELECT connection_id FROM sys.dm_exec_connections WHERE session_id = @@SPID",
         _ => throw new ArgumentOutOfRangeException()
      };
      var identity = Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture)!;
      borrower.Close();
      return identity;
   }

   static HashSet<string> ConnectionsTo(string database, DbConnection observer)
   {
      using var command = observer.CreateCommand();
      command.CommandText = TestEnv.SqlLayer switch
      {
         SqlLayer.PgSql => "SELECT pid FROM pg_stat_activity WHERE datname = @database AND backend_type = 'client backend'",
         SqlLayer.MySql => "SELECT PROCESSLIST_ID FROM performance_schema.threads WHERE PROCESSLIST_DB = @database AND TYPE = 'FOREGROUND'",
         SqlLayer.MsSql => """
            SELECT c.connection_id FROM sys.dm_exec_sessions s JOIN sys.dm_exec_connections c ON s.session_id = c.session_id
            WHERE s.is_user_process = 1 AND s.database_id = DB_ID(@database)
            """,
         _ => throw new ArgumentOutOfRangeException()
      };
      var parameter = command.CreateParameter();
      parameter.ParameterName = "@database";
      parameter.Value = database;
      command.Parameters.Add(parameter);
      using var reader = command.ExecuteReader();
      var identities = new HashSet<string>();
      while(reader.Read()) identities.Add(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)!);
      return identities;
   }
}
