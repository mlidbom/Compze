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

///<summary>A pool returns the server database it held, whose connection its borrower opened and closed: the driver keeps the connection in<br/>
/// its pool, for the process's next borrower of the database, until it has been idle for the time the connection string the DbPool service<br/>
/// lent allows, 10 seconds on PostgreSQL and MySQL.</summary>
public class After_a_pool_returns_a_server_database : DbPoolTestBase
{
   DbConnection? _observer;
   string _database = "", _borrowersConnection = "";
   HashSet<string> _connectionsRightAfterTheReturn = [];

   static bool OnSqlite => TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory;

   ///<summary>Each specification skips SQLite in its own body: a skip here, in the initialization, leaves xUnit never disposing the<br/>
   /// specification, and the pool its base class created is finalized undisposed.</summary>
   static void SkipOnSqlite() => Assert.SkipWhen(OnSqlite, "SQLite has no database server.");

   protected override async Task InitializeAsyncInternal()
   {
      if(OnSqlite) return;

      _observer = CreateConnection(await Pool.ConnectionStringForAsync("observes the other pool's connections"));
      await _observer.OpenAsync(TestContext.Current.CancellationToken);
      await using var container = CreateContainer();
      var returningPool = container.Resolve<DbPool>();
      await using var borrower = CreateConnection(await returningPool.ConnectionStringForAsync("returned to the pool"));
      _database = borrower.Database;
      _borrowersConnection = OpenAndReturnConnection(borrower);
      returningPool.Dispose();
      _connectionsRightAfterTheReturn = ConnectionsTo(_database, _observer);
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_observer != null) await _observer.DisposeAsync(); //A specification skipped on SQLite opened none.
      await base.DisposeAsyncInternal();
   }

   [PCT] public void the_borrowers_connection_is_still_open_for_the_next_borrower_in_the_process()
   {
      SkipOnSqlite();
      _connectionsRightAfterTheReturn.Must().Contain(_borrowersConnection);
   }

   [PCT] public async Task the_driver_closes_the_borrowers_connection_within_30_seconds_of_its_last_use()
   {
      SkipOnSqlite();
      if(TestEnv.SqlLayer is SqlLayer.MsSql) Assert.Skip("SqlClient closes idle connections after 4 to 8 minutes, and has no setting for it.");

      //The driver closes an idle connection at its next pruning: Npgsql's every 10 seconds, MySqlConnector's every 5.
      await _borrowersConnection.PollAwaitAsync(it => !ConnectionsTo(_database, _observer!).Contains(it),
                                                cancellationToken: TestContext.Current.CancellationToken,
                                                pollInterval: PollingInterval.Milliseconds(200), timeout: WaitTimeout.Seconds(30));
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
