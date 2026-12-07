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
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   ///<summary>Ends every client session on <paramref name="database"/> but the one it ends them from, and returns once the server has ended<br/>
   /// each of them.</summary>
   public static void EndEverySessionOn(IReservedDatabase database) => EndSessionsOn(database, application: null);

   ///<summary>Ends the one session that <paramref name="application"/> has open on the fixture's reserved database.
   /// All data connections, including an admitted transaction whose ordering the fixture observes, stay usable.</summary>
   public static void EndTheSessionOf(IReservedDatabase database, string application) => EndSessionsOn(database, application);

   static void EndSessionsOn(IReservedDatabase database, string? application)
   {
      using var control = database.OpenASessionOfItsOwn();
      var server = ServerSessions.Of(control);
      var ending = server.OtherSessionsOnTheDatabase(control, application);
      if(application != null && ending.Count != 1)
         throw new InvalidOperationException($"Expected one session of {application} on the reserved database, found {ending.Count}.");
      foreach(var session in ending) server.End(control, session);

      var waited = Stopwatch.StartNew();
      while(server.OtherSessionsOnTheDatabase(control).Intersect(ending).Any())
      {
         if(waited.Elapsed > Patience) throw new InvalidOperationException($"The database server did not end the sessions on the database within {Patience}.");
         Thread.Sleep(20);
      }
   }

   ///<summary>A database server's way to list the client sessions on a database and end one.</summary>
   abstract class ServerSessions
   {
      ///<summary>Selects the ids of the client sessions on the database but the one running it.</summary>
      protected abstract string SqlSelectingTheOtherSessions { get; }

      protected abstract string ApplicationFilter { get; }

      protected abstract string SqlEnding(long session);

      ///<summary>Whether <paramref name="failure"/>, of ending a session, says that the session had already ended.</summary>
      protected abstract bool HadAlreadyEnded(DbException failure);

      internal IReadOnlyList<long> OtherSessionsOnTheDatabase(DbConnection control, string? application = null)
      {
         using var command = control.CreateCommand();
         command.CommandText = SqlSelectingTheOtherSessions;
         if(application != null)
         {
            command.CommandText += " AND " + ApplicationFilter;
            var parameter = command.CreateParameter();
            parameter.ParameterName = "application";
            parameter.Value = application;
            command.Parameters.Add(parameter);
         }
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

      ///<summary>The way of the server that <paramref name="control"/>, a session of its own, is connected to.</summary>
      internal static ServerSessions Of(DbConnection control) => control switch
      {
         SqlConnection => new SqlServer(),
         NpgsqlConnection => new PostgreSql(),
         MySqlConnection => new MySql(),
         _ => throw new InvalidOperationException($"{control.GetType()} is no connection to a database server.")
      };
   }

   sealed class SqlServer : ServerSessions
   {
      const int NotAnActiveProcessId = 6106;
      protected override string ApplicationFilter => "program_name = @application";
      protected override string SqlSelectingTheOtherSessions => "SELECT session_id FROM sys.dm_exec_sessions WHERE database_id = DB_ID() AND is_user_process = 1 AND session_id <> @@SPID";
      protected override string SqlEnding(long session) => $"KILL {session}";
      protected override bool HadAlreadyEnded(DbException failure) => failure is SqlException { Number: NotAnActiveProcessId };
   }

   ///<remarks>pg_terminate_backend answers false, with a warning, for a session that had already ended.</remarks>
   sealed class PostgreSql : ServerSessions
   {
      protected override string ApplicationFilter => "application_name = @application";
      protected override string SqlSelectingTheOtherSessions => "SELECT pid FROM pg_stat_activity WHERE datname = current_database() AND backend_type = 'client backend' AND pid <> pg_backend_pid()";
      protected override string SqlEnding(long session) => $"SELECT pg_terminate_backend({session})";
      protected override bool HadAlreadyEnded(DbException failure) => false;
   }

   sealed class MySql : ServerSessions
   {
      protected override string ApplicationFilter => "id IN (SELECT PROCESSLIST_ID FROM performance_schema.session_connect_attrs WHERE ATTR_NAME = 'program_name' AND ATTR_VALUE = @application)";
      protected override string SqlSelectingTheOtherSessions => "SELECT id FROM information_schema.processlist WHERE db = DATABASE() AND id <> CONNECTION_ID()";
      protected override string SqlEnding(long session) => $"KILL CONNECTION {session}";
      protected override bool HadAlreadyEnded(DbException failure) => failure is MySqlException { ErrorCode: MySqlErrorCode.NoSuchThread };
   }
}
