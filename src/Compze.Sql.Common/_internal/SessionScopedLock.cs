using System.Transactions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Threading;

namespace Compze.Sql.Common._internal;

///<summary>A lock of the database server's that a database session holds until it releases it or ends, such as SQL Server's application<br/>
/// lock owned by its session: <see cref="Holding{TResult}"/> runs work holding it, on a session of its own, which it opens for the work and<br/>
/// ends after it. Each SQL layer's connection pool makes them, such as the type-id interner's write lock.</summary>
///<remarks>Ending the session is what releases the lock, whatever became of the session: the work may fail, and the session may end under<br/>
/// it, as when the database server ends it. A release command could run on no such session, and its failure would replace the work's.<br/>
/// So the sessions are unpooled: a pooled connection's session outlives the connection's disposal, holding its locks until the pool<br/>
/// reuses or prunes the connection.</remarks>
///<remarks>The lock goes to its next holder once the server has noticed the session end, a moment after the connection's disposal. So the<br/>
/// take must wait for the lock: a take that gives up at once on a held lock would be refused it meanwhile. The process locks, whose takes<br/>
/// don't wait, release theirs with a command before their disposal returns: see <see cref="ProcessLocks.DatabaseServerProcessLocks"/>.</remarks>
///<remarks>This process's holders take turns before each opens its session, so that this process has at most one session that waits for<br/>
/// the lock or holds it, however many of its threads want it at once.</remarks>
sealed class SessionScopedLock<TConnection, TCommand>
   where TConnection : IPoolableConnection, ICompzeDbConnection<TCommand>
   where TCommand : DbCommand
{
   readonly IDbConnectionPool<TConnection, TCommand> _unpooledSessions;
   readonly Action<TConnection> _takeTheLock;
   readonly IMonitor _turnsOfThisProcess = IMonitor.New();

   ///<summary>The lock that <paramref name="takeTheLock"/> takes on a session that <paramref name="unpooledSessions"/> opens, each a session of its<br/>
   /// own that ends as its connection is disposed.</summary>
   internal SessionScopedLock(IDbConnectionPool<TConnection, TCommand> unpooledSessions, Action<TConnection> takeTheLock)
   {
      _unpooledSessions = unpooledSessions;
      _takeTheLock = takeTheLock;
   }

   ///<summary>Runs <paramref name="work"/> on a session of its own that holds the lock, outside any ambient transaction, and then ends the<br/>
   /// session, releasing the lock.</summary>
   internal TResult Holding<TResult>(Func<TConnection, TResult> work) =>
      _turnsOfThisProcess.Locked(() => TransactionScopeCe.Execute(() => _unpooledSessions.UseConnection(session =>
      {
         _takeTheLock(session);
         return work(session);
      }), TransactionScopeOption.Suppress));
}
