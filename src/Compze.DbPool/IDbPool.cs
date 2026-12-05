using Compze.Internals.Logging;

namespace Compze.DbPool;

///<summary>A pool of empty databases for tests: each reservation name gets a database of its own, which the first call for the name<br/>
/// reserves, and the pool holds until it is disposed, when it returns its databases for other pools to reserve and empty again.</summary>
///<remarks>For PostgreSQL, MySQL and SQL Server the databases come from the DbPool service that the test project's build property<br/>
/// <c>CompzeDbPoolService</c> names, such as <c>192.168.0.11:7531</c>, else the one on this machine, at port 7531, which the pools of every<br/>
/// machine using it share. For SQLite they come from the databases that every pool on the machine shares.</remarks>
///<remarks>A reservation lasts the pool's reservation length, counted from the first call for its name, and for that long no other pool<br/>
/// takes the database. Once it has passed, another pool may reserve the database and empty it, even while it is still in use, so<br/>
/// <see cref="IDisposable.Dispose"/> throws if the pool still held it. So a reservation should last longer than the pool is used, and be short<br/>
/// enough that the databases of a pool that is never disposed soon come back to the other pools.</remarks>
public interface IDbPool : IDisposable
{
   ///<summary>Sets the level from which this pool logs, such as <see cref="LogLevel.Warning"/> to leave out its log of each<br/>
   /// reservation. Other pools in the process keep theirs.</summary>
   void SetLogLevel(LogLevel logLevel);

   ///<summary>Declares <paramref name="statements"/>, which create tables that the users of the database reserved for<br/>
   /// <paramref name="reservationName"/> leave to the pool, to the schema the pool sets the database up with as it reserves it.<br/>
   /// Statements declared before are declared once. Once the database is reserved, its schema can't change: statements it lacks throw.</summary>
   void DeclareSchema(string reservationName, IReadOnlyList<string> statements);

   ///<summary>The connection string of the database this pool holds for <paramref name="reservationName"/>: reserved and emptied<br/>
   /// by the first call for the name, the same database on every later call. The first call sets the database up with the schema<br/>
   /// declared for the name by <see cref="DeclareSchema"/>, if any.</summary>
   ///<remarks>The first call for a name reserves and resets its database without holding the pool's lock, so calls for other names<br/>
   /// don't wait for it: a reset can take seconds on a busy server. Calls for the same name wait until its database is ready.</remarks>
   string ConnectionStringFor(string reservationName, CancellationToken cancellationToken = default);

   ///<summary><see cref="ConnectionStringFor"/>, for a caller that awaits it: while the database is reserved, or while another call prepares<br/>
   /// it, the caller holds no thread. Through the DbPool service, a reservation is a call across the network.</summary>
   Task<string> ConnectionStringForAsync(string reservationName, CancellationToken cancellationToken = default);
}
