using System.Transactions;
using Compze.TypeIdentifiers.Sql.Common._internal.SystemBX.TransactionsBX;
using Compze.Threading;

namespace Compze.TypeIdentifiers.Sql.Common._internal;

///<summary>A lock of the database server's that a database session holds until it releases it or ends, such as SQL Server's application<br/>
/// lock owned by its session: <see cref="Holding{TResult}"/> runs work holding it, on a session from a driver pool of the lock's own, which it<br/>
/// gives back once it has released the lock. Each SQL layer's connection pool makes them, such as the type-id interner's write lock.</summary>
///<remarks>A pooled session outlives its connection's disposal, with whatever locks it holds, until the driver hands it out again. So the<br/>
/// lock is released with a command before the session goes back to the pool, and a session that may still hold it is thrown away instead,<br/>
/// ending it, which releases it: one whose take, work or release failed, as when the database server ended the session under it. The work's<br/>
/// failure is what such a call fails with: a release is never tried on a session the work failed on, so its failure can't replace the work's.</remarks>
///<remarks>A take waits for the lock: a holder in another process that threw its session away releases the lock once the server has noticed<br/>
/// the session end, a moment after the session's disposal, and a take that gave up at once on a held lock would be refused it meanwhile.</remarks>
///<remarks>This process's holders take turns before each opens its session, so that this process has at most one session that waits for<br/>
/// the lock or holds it, however many of its threads want it at once.</remarks>
sealed class SessionScopedLock<TConnection> where TConnection : IPoolableConnection
{
   readonly Func<TConnection> _newSession;
   readonly Action<TConnection> _takeTheLock;
   readonly Action<TConnection> _releaseTheLock;
   readonly IMonitor _turnsOfThisProcess = IMonitor.New();

   ///<summary>The lock that <paramref name="takeTheLock"/> takes, and <paramref name="releaseTheLock"/> releases, on a connection that<br/>
   /// <paramref name="newSession"/> makes, from a driver pool that the lock's sessions have to themselves.</summary>
   internal SessionScopedLock(Func<TConnection> newSession, Action<TConnection> takeTheLock, Action<TConnection> releaseTheLock)
   {
      _newSession = newSession;
      _takeTheLock = takeTheLock;
      _releaseTheLock = releaseTheLock;
   }

   ///<summary>Runs <paramref name="work"/> on a session that holds the lock, outside any ambient transaction, and then releases the lock.</summary>
   internal TResult Holding<TResult>(Func<TConnection, TResult> work) =>
      _turnsOfThisProcess.Locked(() => TransactionScopeBX.Execute(() =>
      {
         var session = _newSession();
         var holdsNoLock = false;
         try
         {
            session.Open();
            _takeTheLock(session);
            var result = work(session);
            _releaseTheLock(session);
            holdsNoLock = true;
            return result;
         }
         finally
         {
            if(holdsNoLock) session.Dispose();
            else session.ThrowAwayItsSession();
         }
      }, TransactionScopeOption.Suppress));

   ///<summary>As <see cref="Holding{TResult}"/>, for <paramref name="work"/> that returns nothing.</summary>
   internal void Holding(Action<TConnection> work) => Holding(work.ToFunc());
}
