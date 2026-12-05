using System.Diagnostics;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Compze.Sql.Sqlite._private;

///<summary>The shared-memory file of a WAL database, <c>{database}-shm</c>, while a process that used the database and has exited<br/>
/// still maps it, as Windows leaves a killed process's mapping for a moment after the process is gone. Opening the database then fails<br/>
/// with SQLite's <c>disk I/O error</c>, so a process taking over a database right after its previous process died, such as an<br/>
/// endpoint's replacement, waits that moment out instead.</summary>
///<remarks>The first process to open a WAL database empties its shared-memory file, and Windows refuses to shorten a file that is<br/>
/// mapped. SQLite before 3.54.0 then fails the open with <c>SQLITE_IOERR_TRUNCATE</c>; from 3.54.0 on, it writes zeros over the file<br/>
/// instead (SQLite check-in 5ee733befe, 2026-10-05).</remarks>
static class SharedMemoryFileOfAnExitedProcess
{
   //hack: Waits out a mapping an exited process left, on the error SQLite before 3.54.0 gives for it. Delete this type once Compze
   //   bundles SQLite 3.54.0 or later. See sqlite-shared-memory-file-of-an-exited-process in dev_docs/hacks-and-fragile-ways.md.
   static readonly TimeSpan PatienceWithTheExitedProcess = TimeSpan.FromSeconds(30);
   static readonly TimeSpan FirstPause = TimeSpan.FromMilliseconds(10);
   static readonly TimeSpan LongestPause = TimeSpan.FromMilliseconds(200);
   static readonly ILogger Log = CompzeLogger.For(typeof(SharedMemoryFileOfAnExitedProcess));

   ///<summary>Runs <paramref name="openTheWal"/>, the connection's first use of <paramref name="connection"/>'s database, again until<br/>
   /// it no longer fails on a mapping that an exited process left of the database's shared-memory file, or until the patience with<br/>
   /// that process runs out.</summary>
   internal static void WaitOutItsMapping(SqliteConnection connection, Action openTheWal)
   {
      var waited = Stopwatch.StartNew();
      var pause = FirstPause;
      while(true)
      {
         try
         {
            openTheWal();
            ReportTheWaitIfAny(connection, waited, pause);
            return;
         }
         catch(SqliteException failure) when(IsTheMappingOfAnExitedProcess(failure) && waited.Elapsed < PatienceWithTheExitedProcess)
         {
            Thread.Sleep(pause);
            pause = NextPause(pause);
         }
      }
   }

   ///<summary>As <see cref="WaitOutItsMapping"/>, holding no thread while it waits.</summary>
   internal static async Task WaitOutItsMappingAsync(SqliteConnection connection, Func<Task> openTheWal, CancellationToken cancellationToken)
   {
      var waited = Stopwatch.StartNew();
      var pause = FirstPause;
      while(true)
      {
         try
         {
            await openTheWal().caf();
            ReportTheWaitIfAny(connection, waited, pause);
            return;
         }
         catch(SqliteException failure) when(IsTheMappingOfAnExitedProcess(failure) && waited.Elapsed < PatienceWithTheExitedProcess)
         {
            await Task.Delay(pause, cancellationToken).caf();
            pause = NextPause(pause);
         }
      }
   }

   ///<summary>True for SQLite's failure to shorten a file as it first opens the database's WAL: the emptying of the shared-memory file,<br/>
   /// which a mapping of that file refuses.</summary>
   static bool IsTheMappingOfAnExitedProcess(SqliteException failure) => failure.SqliteExtendedErrorCode == raw.SQLITE_IOERR_TRUNCATE;

   static void ReportTheWaitIfAny(SqliteConnection connection, Stopwatch waited, TimeSpan pause)
   {
      if(pause == FirstPause) return;
      Log.Info($"Waited {waited.Elapsed.TotalMilliseconds:F0} ms to open the SQLite database {connection.DataSource}, whose shared-memory file an exited process still mapped.");
   }

   static TimeSpan NextPause(TimeSpan pause) => pause + pause < LongestPause ? pause + pause : LongestPause;
}
