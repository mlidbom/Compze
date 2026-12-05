using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Ends the sessions on one database of the current test's database server, as an administrator, or a test database pool resetting<br/>
/// the database, may while they work: lets a specification see what code does when the database server ends its session under it.</summary>
public static class ServerDatabaseSessions
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   ///<summary>Ends every client session on the database <paramref name="connectionString"/> names but the one it ends them from, and returns<br/>
   /// once the server has ended each of them.</summary>
   public static void EndEverySessionOn(string connectionString)
   {
      var server = ServerSessions.OfTheCurrentSqlLayer(connectionString);
      using var control = server.Control;
      control.Open();
      var ending = server.OtherSessionsOnTheDatabase(control);
      foreach(var session in ending) server.End(control, session);

      var waited = Stopwatch.StartNew();
      while(server.OtherSessionsOnTheDatabase(control).Intersect(ending).Any())
      {
         if(waited.Elapsed > Patience) throw new InvalidOperationException($"The database server did not end the sessions on the database within {Patience}.");
         Thread.Sleep(20);
      }
   }

   ///<summary>The current test's database server's way to list the client sessions on a database and end one.</summary>
   abstract class ServerSessions
   {
      ///<summary>An unpooled connection to the database, which lists and ends the other sessions on it.</summary>
      internal abstract DbConnection Control { get; }

      ///<summary>Selects the ids of the client sessions on the database but the one running it.</summary>
      protected abstract string SqlSelectingTheOtherSessions { get; }

      protected abstract string SqlEnding(long session);

      ///<summary>Whether <paramref name="failure"/>, of ending a session, says that the session had already ended.</summary>
      protected abstract bool HadAlreadyEnded(DbException failure);

      internal IReadOnlyList<long> OtherSessionsOnTheDatabase(DbConnection control)
      {
         using var command = control.CreateCommand();
         command.CommandText = SqlSelectingTheOtherSessions;
         using var reader = command.ExecuteReader();
         var sessions = new List<long>();
         while(reader.Read()) sessions.Add(Convert.ToInt64(reader.GetValue(0), CultureInfo.InvariantCulture));
         return sessions;
      }

      internal void End(DbConnection control, long session)
      {
         using var command = control.CreateCommand();
         command.CommandText = SqlEnding(session);
         try
         {
            command.ExecuteNonQuery();
         }
         catch(DbException failure) when(HadAlreadyEnded(failure)) {} //A session that ended between the listing and its end is ended.
      }

      internal static ServerSessions OfTheCurrentSqlLayer(string connectionString) => TestEnv.SqlLayer switch
      {
         SqlLayer.MsSql => new SqlServer(connectionString),
         SqlLayer.PgSql => new PostgreSql(connectionString),
         SqlLayer.MySql => new MySql(connectionString),
         var other => throw new InvalidOperationException($"{other} is not a server database.")
      };
   }

   sealed class SqlServer(string connectionString) : ServerSessions
   {
      const int NotAnActiveProcessId = 6106;
      internal override DbConnection Control { get; } = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
      protected override string SqlSelectingTheOtherSessions => "SELECT session_id FROM sys.dm_exec_sessions WHERE database_id = DB_ID() AND is_user_process = 1 AND session_id <> @@SPID";
      protected override string SqlEnding(long session) => $"KILL {session}";
      protected override bool HadAlreadyEnded(DbException failure) => failure is SqlException { Number: NotAnActiveProcessId };
   }

   ///<remarks>pg_terminate_backend answers false, with a warning, for a session that had already ended.</remarks>
   sealed class PostgreSql(string connectionString) : ServerSessions
   {
      internal override DbConnection Control { get; } = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false, Enlist = false }.ConnectionString);
      protected override string SqlSelectingTheOtherSessions => "SELECT pid FROM pg_stat_activity WHERE datname = current_database() AND backend_type = 'client backend' AND pid <> pg_backend_pid()";
      protected override string SqlEnding(long session) => $"SELECT pg_terminate_backend({session})";
      protected override bool HadAlreadyEnded(DbException failure) => false;
   }

   sealed class MySql(string connectionString) : ServerSessions
   {
      internal override DbConnection Control { get; } = new MySqlConnection(new MySqlConnectionStringBuilder(connectionString) { Pooling = false, AutoEnlist = false }.ConnectionString);
      protected override string SqlSelectingTheOtherSessions => "SELECT id FROM information_schema.processlist WHERE db = DATABASE() AND id <> CONNECTION_ID()";
      protected override string SqlEnding(long session) => $"KILL CONNECTION {session}";
      protected override bool HadAlreadyEnded(DbException failure) => failure is MySqlException { ErrorCode: MySqlErrorCode.NoSuchThread };
   }
}
