using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Threading.Tasks;

namespace Compze.Sql.Common._private.ProcessLocks;

///<summary>A held lock of a database server's <see cref="IDatabaseProcessLocks"/> in the form of the database session that holds it: the<br/>
/// servers' session-scoped locks are held until their session releases them or ends, so holding the lock is keeping this session, and<br/>
/// disposing it releases the lock, as the process dying does, which ends the session.</summary>
///<remarks>A ping keeps the session alive. It defeats what reaps idle database sessions, such as cloud database gateways: a reaped session<br/>
/// would release the lock under a live, healthy holder. And it detects the session dying, as when the database becomes unreachable from<br/>
/// this process, which it reports through <c>onLostWhileHeld</c>: another process may then take the lock while this one still holds it, so<br/>
/// the report must be loud.</remarks>
///<remarks>Disposal releases the lock explicitly, with the release command the engine gives, and returns only once that has completed, so<br/>
/// that the lock's next holder can take it at once. Then the session goes back to its driver pool, holding no lock. A session that may<br/>
/// still hold the lock is thrown away instead, which ends it, releasing the lock: one whose release failed, and one whose keepalive failed,<br/>
/// which may have failed with the session still alive, as on a timeout. See <see cref="DatabaseServerProcessLocks{TConnection,TSettings}"/>.</remarks>
sealed class DatabaseProcessLockSession : IDatabaseProcessLockHold
{
   ///<summary>Well inside every common window for reaping idle sessions (cloud database gateways commonly reap at several minutes), and the<br/>
   /// longest it takes to find the session dead. No correctness rides on it: a paused holder keeps its session, and so its lock.</summary>
   static readonly TimeSpan KeepaliveInterval = TimeSpan.FromSeconds(30);

   readonly DbConnection _session;
   readonly Action<DbCommand> _setUpTheRelease;
   readonly Action _throwTheSessionAway;
   readonly Action<Exception> _onLostWhileHeld;
   readonly Func<DbCommand, CancellationToken, Task> _executeKeepalivePingAsync;
   readonly Func<DbException, bool> _isCommandCancellation;
   readonly CancellationTokenSource _release = new();
   readonly Task _keepaliveLoop;
   bool _sessionDiedUnderALiveHolder;
   int _disposed;

   ///<summary>The hold of a lock that <paramref name="session"/> holds: <paramref name="setUpTheRelease"/> sets up the command that releases it,<br/>
   /// and <paramref name="throwTheSessionAway"/> ends the session, rather than giving it back to its driver pool, when it may still hold it.</summary>
   internal DatabaseProcessLockSession(DbConnection session, Action<DbCommand> setUpTheRelease, Action throwTheSessionAway, Func<DbException, bool> isCommandCancellation, Func<DbCommand, CancellationToken, Task> executeKeepalivePingAsync, Action<Exception> onLostWhileHeld)
   {
      _session = session;
      _setUpTheRelease = setUpTheRelease;
      _throwTheSessionAway = throwTheSessionAway;
      _onLostWhileHeld = onLostWhileHeld;
      _isCommandCancellation = isCommandCancellation;
      _executeKeepalivePingAsync = executeKeepalivePingAsync;
      _keepaliveLoop = TaskCE.RunAsync(KeepTheSessionAliveUntilReleasedAsync);
   }

   async Task KeepTheSessionAliveUntilReleasedAsync()
   {
      while(true)
      {
         await Task.Delay(KeepaliveInterval, _release.Token).caf(ConfigureAwaitOptions.SuppressThrowing);
         if(_release.IsCancellationRequested)
            return;

         try
         {
            var ping = _session.CreateCommand();
            await using var _ = ping.caf();
            ping.SetCommandText("SELECT 1");
            await _executeKeepalivePingAsync(ping, _release.Token).caf();
         }
         catch(OperationCanceledException) when(_release.IsCancellationRequested) { return; }
         catch(DbException failure) when(_release.IsCancellationRequested && _isCommandCancellation(failure)) { return; }
#pragma warning disable CA1031 // Any failure means the session's health is unknown, so the lock must be presumed lost; the report is loud, never swallowed.
         catch(Exception sessionDeath)
#pragma warning restore CA1031
         {
            _sessionDiedUnderALiveHolder = true;
            _onLostWhileHeld(sessionDeath);
            return;
         }
      }
   }

   public void Dispose()
   {
      if(!IsTheFirstDisposal()) return;
      var released = false;
      try
      {
         using var releaseSignal = _release;
         _release.Cancel();
         //todo:urgent: blocks until a thread-pool task ends, so the disposal stalls while the pool is busy. The memory image state store, which
         //   disposes its lock's hold synchronously, becomes IAsyncDisposable with dev_docs/TODO/container-disposal-of-async-only-components.md
         //   (Magnus, 2026-11-24).
#pragma warning disable VSTHRD002 // The hold's synchronous Dispose waits for its keepalive loop to end.
         _keepaliveLoop.Wait();
#pragma warning restore VSTHRD002
         if(_sessionDiedUnderALiveHolder) return;
         //After the keepalive loop has stopped, so that the release has the session to itself.
         using(var release = _session.CreateCommand())
         {
            _setUpTheRelease(release);
            release.ExecuteNonQuery();
         }

         released = true;
      }
      finally
      {
         if(released) _session.Dispose();
         else _throwTheSessionAway();
      }
   }

   public async ValueTask DisposeAsync()
   {
      if(!IsTheFirstDisposal()) return;
      var released = false;
      try
      {
         using var releaseSignal = _release;
         await _release.CancelAsync().caf();
         await _keepaliveLoop.caf();
         if(_sessionDiedUnderALiveHolder) return;
         //After the keepalive loop has stopped, so that the release has the session to itself.
         var release = _session.CreateCommand();
         await using(release.caf())
         {
            _setUpTheRelease(release);
            await release.ExecuteNonQueryAsync().caf();
         }

         released = true;
      }
      finally
      {
         if(released) await _session.DisposeAsync().caf();
         else _throwTheSessionAway();
      }
   }

   bool IsTheFirstDisposal() => Interlocked.Exchange(ref _disposed, 1) == 0;
}
