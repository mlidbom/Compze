using Compze.DbPool.Sqlite;
using Compze.Must;
using Compze.xUnitBDD;
using JetBrains.Annotations;

namespace Compze.DbPool.Tests.MachineWideState;

///<summary>The file in <c>Compze\SharedFiles</c> in the local application data folder that the SQLite pools on a machine keep their<br/>
/// reservations in. Older and newer DbPool versions on one machine reserve the same databases together only while they keep them in the<br/>
/// same file, so its name changes only with the form the reservations are stored in, whose version ends it.</summary>
///<remarks>A reservation writes the file. The specifications read only when it was written: a process that holds the file open, as a read<br/>
/// of its content would, makes the pools' writes of it fail on Windows.</remarks>
public class The_file_that_the_reservations_are_kept_in
{
   [XF] public void of_a_pool_of_SQLite_databases_in_files_is_Compze_DbPool_Sqlite__private_SqliteDbPoolSqlLayer_v5_mmf()
   {
      using var pool = IDbPool.Sqlite();
      TheStateFileAfterAReservationBy(pool, "Compze.DbPool.Sqlite._private.SqliteDbPoolSqlLayer_v5.mmf")
        .Must().Satisfy(it => it.WasWrittenByTheReservation);
   }

   [XF] public void of_a_pool_of_in_memory_SQLite_databases_is_Compze_DbPool_Sqlite__private_SqliteMemoryDbPoolSqlLayer_v5_mmf()
   {
      using var pool = IDbPool.SqliteMemory();
      TheStateFileAfterAReservationBy(pool, "Compze.DbPool.Sqlite._private.SqliteMemoryDbPoolSqlLayer_v5.mmf")
        .Must().Satisfy(it => it.WasWrittenByTheReservation);
   }

   ///<summary>Room for the file system's clock, which ticks more coarsely than <see cref="DateTime.UtcNow"/>.</summary>
   static readonly TimeSpan TheFileSystemsClocksTick = TimeSpan.FromSeconds(1);

   ///<summary>Reserves a database by <paramref name="pool"/>, and tells whether the state file named <paramref name="fileName"/> was written<br/>
   /// since just before.</summary>
   static StateFile TheStateFileAfterAReservationBy(IDbPool pool, string fileName)
   {
      var justBeforeTheReservation = DateTime.UtcNow - TheFileSystemsClocksTick;
      pool.ConnectionStringFor($"kept in {fileName}");

      var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Compze", "SharedFiles", fileName);
      return new StateFile(path, justBeforeTheReservation, File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null);
   }

   ///<summary>What a specification found of a state file: its path, and when it was last written, if it exists. A failed assertion's message<br/>
   /// shows them all.</summary>
   [UsedImplicitly(ImplicitUseTargetFlags.Members)] sealed class StateFile(string path, DateTime justBeforeTheReservation, DateTime? lastWritten)
   {
      public string Path { get; } = path;
      public DateTime JustBeforeTheReservation { get; } = justBeforeTheReservation;
      public DateTime? LastWritten { get; } = lastWritten;
      public bool WasWrittenByTheReservation => LastWritten >= JustBeforeTheReservation;
   }
}
