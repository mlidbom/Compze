using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using Compze.DbPool;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Ends the sessions on a database a test's DbPool holds, as an administrator, or a test database pool resetting<br/>
/// the database, may while they work: lets a specification see what code does when the database server ends its session under it.</summary>
public static class ServerDatabaseSessions
{
   static readonly TimeSpan SessionTerminationTimeout = TimeSpan.FromSeconds(30);

   ///<summary>The name the database server shows for the sessions that hold Compze's database process locks: the application name their<br/>
   /// connections give it.</summary>
   const string ProcessLockApplicationName = "Compze process locks";

   ///<summary>Ends every client session on <paramref name="database"/> but the one it ends them from, and returns once the server has ended<br/>
   /// each of them.</summary>
   public static void EndOtherSessions(IReservedDatabase database) => EndSessions(database, (server, control) => server.GetOtherSessions(control));

   ///<summary>Ends the sessions on <paramref name="database"/> that Compze's database process locks are held by, or wait in their pool to be,<br/>
   /// such as those of an exactly-once endpoint's process lock and of a memory image state store's lock on its tables, as an administrator<br/>
   /// may, and returns once the server has ended each of them. The other sessions, such as those of units of work, go on.</summary>
   public static void EndProcessLockSessions(IReservedDatabase database) =>
      EndSessions(database, (server, control) => server.GetProcessLockSessions(control));

   ///<summary>Ends only <paramref name="fixtureConnection"/>'s session on the reserved <paramref name="database"/>.</summary>
   public static void EndSession(IReservedDatabase database, DbConnection fixtureConnection) =>
      EndSessions(database, (server, control) =>
      {
         if(fixtureConnection.GetType() != control.GetType() || fixtureConnection.DataSource != control.DataSource || fixtureConnection.Database != control.Database)
            throw new InvalidOperationException("The captured connection belongs to another database.");
         var id = fixtureConnection switch
         {
            SqlConnection sqlServer => sqlServer.ServerProcessId,
            NpgsqlConnection postgreSql => postgreSql.ProcessID,
            MySqlConnection mySql => mySql.ServerThread,
            _ => throw new InvalidOperationException($"Unknown database driver {fixtureConnection.GetType()}.")
         };
         return [server.GetOtherSessions(control).Single(session => session == id)];
      });

   ///<summary>Ends the sessions on <paramref name="database"/> that <paramref name="sessionsToEnd"/> selects, given the server's way and a session<br/>
   /// of its own on the database, and returns once the server has ended each of them.</summary>
   static void EndSessions(IReservedDatabase database, Func<ServerSessions, DbConnection, IReadOnlyList<long>> sessionsToEnd)
   {
      using var control = database.OpenIndependentSession();
      var server = ServerSessions.Create(control);
      var ending = sessionsToEnd(server, control);
      foreach(var session in ending) server.End(control, session);

      var waited = Stopwatch.StartNew();
      while(server.GetOtherSessions(control).Intersect(ending).Any())
      {
         if(waited.Elapsed > SessionTerminationTimeout) throw new InvalidOperationException($"The database server did not end the sessions on the database within {SessionTerminationTimeout}.");
         Thread.Sleep(20);
      }
   }

   ///<summary>A database server's way to list the client sessions on a database and end one.</summary>
   abstract class ServerSessions
   {
      ///<summary>Selects the ids of the client sessions on the database but the one running it.</summary>
      protected abstract string SelectOtherSessionsSql { get; }

      ///<summary>Selects the ids of the client sessions on the database that the server shows as <see cref="ServerDatabaseSessions.ProcessLockApplicationName"/>'s.</summary>
      protected abstract string SelectProcessLockSessionsSql { get; }

      protected abstract string GetEndSessionSql(long session);

      ///<summary>Whether <paramref name="failure"/>, of ending a session, says that the session had already ended.</summary>
      protected abstract bool IsSessionAlreadyClosed(DbException failure);

      internal IReadOnlyList<long> GetOtherSessions(DbConnection control) => GetSessions(control, SelectOtherSessionsSql);

      internal IReadOnlyList<long> GetProcessLockSessions(DbConnection control) => GetSessions(control, SelectProcessLockSessionsSql);

      static IReadOnlyList<long> GetSessions(DbConnection control, string sql)
      {
         using var command = control.CreateCommand();
         command.CommandText = sql;
         using var reader = command.ExecuteReader();
         var sessions = new List<long>();
         while(reader.Read()) sessions.Add(Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture));
         return sessions;
      }

      internal void End(DbConnection control, long session)
      {
         using var command = control.CreateCommand();
         command.CommandText = GetEndSessionSql(session);
         try
         {
            command.ExecuteNonQuery();
         }
         catch(DbException failure) when(IsSessionAlreadyClosed(failure)) {} //A session that ended between the listing and its end is ended.
      }

      ///<summary>The way of the server that <paramref name="control"/>, a session of its own, is connected to.</summary>
      internal static ServerSessions Create(DbConnection control) => control switch
      {
         SqlConnection => new SqlServer(),
         NpgsqlConnection => new PostgreSql(),
         MySqlConnection => new MySql(),
         _ => throw new InvalidOperationException($"{control.GetType()} is no connection to a database server.")
      };
   }

   sealed class SqlServer : ServerSessions
   {
      const int InactiveProcessIdError = 6106;
      protected override string SelectOtherSessionsSql => "SELECT session_id FROM sys.dm_exec_sessions WHERE database_id = DB_ID() AND is_user_process = 1 AND session_id <> @@SPID";
      protected override string SelectProcessLockSessionsSql => $"{SelectOtherSessionsSql} AND program_name = '{ProcessLockApplicationName}'";
      protected override string GetEndSessionSql(long session) => $"KILL {session}";
      protected override bool IsSessionAlreadyClosed(DbException failure) => failure is SqlException { Number: InactiveProcessIdError };
   }

   ///<remarks>pg_terminate_backend returns false, with a warning, for a session that had already ended.</remarks>
   sealed class PostgreSql : ServerSessions
   {
      protected override string SelectOtherSessionsSql => "SELECT pid FROM pg_stat_activity WHERE datname = current_database() AND backend_type = 'client backend' AND pid <> pg_backend_pid()";
      protected override string SelectProcessLockSessionsSql => $"{SelectOtherSessionsSql} AND application_name = '{ProcessLockApplicationName}'";
      protected override string GetEndSessionSql(long session) => $"SELECT pg_terminate_backend({session})";
      protected override bool IsSessionAlreadyClosed(DbException failure) => false;
   }

   sealed class MySql : ServerSessions
   {
      protected override string SelectOtherSessionsSql => "SELECT id FROM information_schema.processlist WHERE db = DATABASE() AND id <> CONNECTION_ID()";

      ///<remarks>MySQL shows no application name in its process list: MySqlConnector gives it as the connection attribute <c>program_name</c>.</remarks>
      protected override string SelectProcessLockSessionsSql =>
         $"{SelectOtherSessionsSql} AND id IN (SELECT PROCESSLIST_ID FROM performance_schema.session_account_connect_attrs WHERE ATTR_NAME = 'program_name' AND ATTR_VALUE = '{ProcessLockApplicationName}')";
      protected override string GetEndSessionSql(long session) => $"KILL CONNECTION {session}";
      protected override bool IsSessionAlreadyClosed(DbException failure) => failure is MySqlException { ErrorCode: MySqlErrorCode.NoSuchThread };
   }
}
