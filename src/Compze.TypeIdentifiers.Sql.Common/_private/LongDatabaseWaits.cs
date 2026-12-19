using System.Diagnostics;
using System.Text.RegularExpressions;
using Compze.Internals.Logging;

namespace Compze.TypeIdentifiers.Sql.Common._private;

///<summary>Says in the log, as a warning, when a call to the database took long: a connection's open, a statement, or a query until its<br/>
/// result began to arrive. It names what the call waited for, such as the statement, and how long it took.</summary>
///<remarks>Why: a call takes milliseconds while its database server is well. One that took seconds, such as on a server that stalled on its<br/>
/// disk, ate much of the time of whatever waited for it, such as a test or a delivery, and nothing said so: the log showed only what<br/>
/// gave up waiting. A query is timed until its result begins to arrive, not through its caller's read of it, which may be long by design,<br/>
/// such as a memory image reloading every row.</remarks>
///<remarks>A call that throws says nothing here: its exception tells what happened.</remarks>
static partial class LongDatabaseWaits
{
   ///<summary>How long a call may take before the log says so: far above the milliseconds a call takes while its server is well, and the<br/>
   /// hundreds a loaded server may add, and far below the ten seconds that the waits for such work in Compze allow, such as a testing<br/>
   /// host's wait for its endpoints to come to rest.</summary>
   static readonly TimeSpan Long = TimeSpan.FromSeconds(2);

   ///<summary>The most of a statement's text the log shows: enough to tell a statement of Compze's from another.</summary>
   const int MostOfAStatementShown = 300;

   static readonly ILogger Log = CompzeLogger.For(typeof(LongDatabaseWaits));

   ///<summary>Says so if <paramref name="command"/>'s statements, which started at the <see cref="Stopwatch.GetTimestamp"/><br/>
   /// <paramref name="startedAt"/>, took long.</summary>
   internal static void SayIfTheStatementTookLong(long startedAt, DbCommand command)
   {
      var took = Stopwatch.GetElapsedTime(startedAt);
      if(took < Long) return;
      Log.Warning($"A SQL statement took {took.TotalSeconds:F1} s, on {command.Connection?.DataSource}, database {command.Connection?.Database}: {Shortened(command.CommandText)}");
   }

   ///<summary>Says so if <paramref name="command"/>'s query, which started at the <see cref="Stopwatch.GetTimestamp"/><br/>
   /// <paramref name="startedAt"/>, took long until its result began to arrive.</summary>
   internal static void SayIfTheQueryTookLong(long startedAt, DbCommand command)
   {
      var took = Stopwatch.GetElapsedTime(startedAt);
      if(took < Long) return;
      Log.Warning($"A SQL query took {took.TotalSeconds:F1} s until its result began to arrive, on {command.Connection?.DataSource}, database {command.Connection?.Database}: {Shortened(command.CommandText)}");
   }

   ///<summary>Says so if opening <paramref name="connection"/>, which started at the <see cref="Stopwatch.GetTimestamp"/><br/>
   /// <paramref name="startedAt"/>, took long: for a test database pool's connection, that includes reserving its database.</summary>
   internal static void SayIfTheOpenTookLong(long startedAt, DbConnection connection)
   {
      var took = Stopwatch.GetElapsedTime(startedAt);
      if(took < Long) return;
      Log.Warning($"Opening a connection took {took.TotalSeconds:F1} s, to {connection.DataSource}, database {connection.Database}");
   }

   ///<summary><paramref name="statement"/> on one line, each run of whitespace a single space, and cut at<br/>
   /// <see cref="MostOfAStatementShown"/> characters.</summary>
   static string Shortened(string statement)
   {
      var oneLine = Whitespace().Replace(statement, " ").Trim();
      return oneLine.Length <= MostOfAStatementShown ? oneLine : $"{oneLine[..MostOfAStatementShown]}…";
   }

   [GeneratedRegex(@"\s+")]
   private static partial Regex Whitespace();
}
