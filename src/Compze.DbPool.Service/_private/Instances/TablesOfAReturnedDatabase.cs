namespace Compze.DbPool.Service._private.Instances;

///<summary>A database set up with tables, which its pool returned, and how its tables differ from those it was set up with, as the service<br/>
/// found them by comparing its catalog with the one it had right after its set-up.</summary>
sealed class TablesOfAReturnedDatabase
{
   internal TablesOfAReturnedDatabase(PoolDatabase asReserved, IReadOnlyList<string> changes)
   {
      AsReserved = asReserved;
      Changes = changes;
   }

   ///<summary>The database as it was while its pool held it, under its reservation name.</summary>
   internal PoolDatabase AsReserved { get; }

   ///<summary>What its catalog has that it lacked right after the set-up, and what it lacks that it had, a line each: none when its tables are<br/>
   /// as they were set up.</summary>
   internal IReadOnlyList<string> Changes { get; }

   internal bool AreAsSetUp => Changes.Count == 0;

   ///<summary>The database, under its reservation name, and its <see cref="Changes"/>, as a refusal or the log names them.</summary>
   public override string ToString() => $"the database reserved as '{AsReserved.ReservationName}', {AsReserved.Name}: {string.Join("; ", Changes)}";
}
