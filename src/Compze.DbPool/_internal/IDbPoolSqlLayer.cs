namespace Compze.DbPool._internal;

///<summary>How the pools of a SQLite provider create, reset and delete the databases that every pool on this machine shares: the<br/>
/// machine-wide state says which are reserved, and the layer does the rest, in the reserving pool's process.</summary>
interface IDbPoolSqlLayer
{
   ///<summary>The name of the <see cref="_private.DbPoolMachineWideState"/> that the pools of this layer reserve their databases in, on this<br/>
   /// machine. Every DbPool version that lends the layer's databases must name it the same, or an older and a newer one would reserve the<br/>
   /// same databases apart: so it never changes.</summary>
   string MachineWideStateName { get; }

   void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken);

   string ConnectionStringFor(DbPoolDatabase db);

   void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases)
   {
   }

   void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken);

   ///<summary>How many databases the pools on a machine may create with this SQL layer, 100 unless the layer says otherwise. Once that many<br/>
   /// exist and all are reserved, a reservation waits for one to be released.</summary>
   ///<remarks>Each database the pools create stays, for later reservations to reuse: on a database server, each one takes the server's disk<br/>
   /// space for good. A test suite that holds more databases at once than this, such as one that runs many tests at once on a machine with<br/>
   /// many processors, waits for them, and its tests time out.</remarks>
   int MaximumNumberOfDatabases
   {
      get => 100;
   }
}
