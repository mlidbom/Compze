namespace Compze.Sql.Common._internal;

///<summary>What every driver pool of the sessions that hold a database server's session-scoped locks has in common, whichever its engine:<br/>
/// the pool of a <see cref="SessionScopedLock{TConnection}"/>'s sessions, and that of the process locks' sessions.</summary>
static class PoolsOfSessionsThatHoldLocks
{
   ///<summary>The most sessions such a pool has at once: the drivers' own default, rather than the limit that the database's own connections<br/>
   /// may be configured with, which counts the units of work at once, not the locks a process holds at once.</summary>
   internal const int MostSessionsAtOnce = 100;
}
