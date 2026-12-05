using System.Transactions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.SystemCE;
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
sealed class SessionScopedLock<TConnection> where TConnection : IPoolableConnection
{
   readonly Func<string> _unpooledConnectionString;
   readonly Func<string, TConnection> _connectionTo;
   readonly Action<TConnection> _takeTheLock;
   readonly IMonitor _turnsOfThisProcess = IMonitor.New();

   ///<summary>The lock that <paramref name="takeTheLock"/> takes on a connection that <paramref name="connectionTo"/> makes to<br/>
   /// <paramref name="unpooledConnectionString"/>, a connection string that turns pooling off, so that the connection's disposal ends its session.</summary>
   internal SessionScopedLock(Func<string> unpooledConnectionString, Func<string, TConnection> connectionTo, Action<TConnection> takeTheLock)
   {
      _unpooledConnectionString = unpooledConnectionString;
      _connectionTo = connectionTo;
      _takeTheLock = takeTheLock;
   }

   ///<summary>Runs <paramref name="work"/> on a session of its own that holds the lock, outside any ambient transaction, and then ends the<br/>
   /// session, releasing the lock.</summary>
   internal TResult Holding<TResult>(Func<TConnection, TResult> work) =>
      _turnsOfThisProcess.Locked(() => TransactionScopeCe.Execute(() =>
      {
         using var session = _connectionTo(_unpooledConnectionString());
         session.Open();
         _takeTheLock(session);
         return work(session);
      }, TransactionScopeOption.Suppress));

   ///<summary>As <see cref="Holding{TResult}"/>, for <paramref name="work"/> that returns nothing.</summary>
   internal void Holding(Action<TConnection> work) => Holding(work.ToFunc());
}
