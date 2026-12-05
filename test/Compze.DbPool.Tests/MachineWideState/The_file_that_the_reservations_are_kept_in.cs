using System.Text;
using Compze.DbPool.Sqlite;
using Compze.Must;
using Compze.xUnitBDD;
using JetBrains.Annotations;

namespace Compze.DbPool.Tests.MachineWideState;

///<summary>The file in <c>Compze\SharedFiles</c> in the local application data folder that the SQLite pools on a machine keep their<br/>
/// reservations in. Older and newer DbPool versions on one machine reserve the same databases together only while they keep them in the<br/>
/// same file, so its name changes only with the form the reservations are stored in, whose version ends it.</summary>
public class The_file_that_the_reservations_are_kept_in
{
   [XF] public void of_a_pool_of_SQLite_databases_in_files_is_Compze_DbPool_Sqlite__private_SqliteDbPoolSqlLayer_v4_mmf()
   {
      using var pool = IDbPool.Sqlite();
      TheStateFileAfterAReservationBy(pool, "Compze.DbPool.Sqlite._private.SqliteDbPoolSqlLayer_v4.mmf")
        .Must().Satisfy(it => it.HoldsTheReservation);
   }

   [XF] public void of_a_pool_of_in_memory_SQLite_databases_is_Compze_DbPool_Sqlite__private_SqliteMemoryDbPoolSqlLayer_v4_mmf()
   {
      using var pool = IDbPool.SqliteMemory();
      TheStateFileAfterAReservationBy(pool, "Compze.DbPool.Sqlite._private.SqliteMemoryDbPoolSqlLayer_v4.mmf")
        .Must().Satisfy(it => it.HoldsTheReservation);
   }

   ///<summary>Reserves a database by <paramref name="pool"/> under a reservation name no other pool uses, and tells whether the state file<br/>
   /// named <paramref name="fileName"/> holds that name: written by the serializer as UTF-8 or as UTF-16.</summary>
   static StateFile TheStateFileAfterAReservationBy(IDbPool pool, string fileName)
   {
      var reservationName = $"kept in {fileName} {Guid.NewGuid()}";
      pool.ConnectionStringFor(reservationName);

      var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Compze", "SharedFiles", fileName);
      if(!File.Exists(path)) return new StateFile(path, exists: false, holdsTheReservation: false);

      using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      using var content = new MemoryStream();
      file.CopyTo(content);
      var bytes = content.ToArray();
      return new StateFile(path, exists: true, holdsTheReservation: Holds(bytes, Encoding.UTF8.GetBytes(reservationName)) || Holds(bytes, Encoding.Unicode.GetBytes(reservationName)));

      static bool Holds(byte[] bytes, byte[] sought) => bytes.AsSpan().IndexOf(sought) >= 0;
   }

   ///<summary>What a specification found of a state file: its path, whether it exists, and whether it holds the reservation the specification made.<br/>
   /// A failed assertion's message shows them all.</summary>
   [UsedImplicitly(ImplicitUseTargetFlags.Members)] sealed class StateFile(string path, bool exists, bool holdsTheReservation)
   {
      public string Path { get; } = path;
      public bool Exists { get; } = exists;
      public bool HoldsTheReservation { get; } = holdsTheReservation;
   }
}
