using Compze.Threading.Interprocess._private;

namespace Compze.Threading.Interprocess;

/// <summary>
/// An <see cref="IAwaitableCriticalSection"/> backed by a system <see cref="Mutex"/> for cross-process synchronization.
/// Uses an <see cref="InterprocessChangeCounter"/> to avoid evaluating the user condition on every poll interval.
/// The condition is only evaluated when the counter changes (i.e., an update lock was released).
/// Waiters poll for such changes eagerly as a wait starts, and back off as it grows, to at most 50 milliseconds apart: a trade of signal-detection latency against power draw.
/// Must be disposed to release the underlying OS handle.
/// </summary>
///<remarks>A synchronous condition wait releases every level of this mutex while it waits. If the wait is cancelled, the calling thread<br/>
/// regains any locks it held on entry before it observes cancellation. A caller that entered without a lock can leave a cancelled wait<br/>
/// while another thread or process still holds the mutex.<br/>
/// Restoration uses the wait's lock acquisition timeout. If restoration times out or is interrupted, the caller has lost its outer locks.<br/>
/// Unwind those scopes before continuing to use the protected state. Disposing them leaves subsequent acquisitions alone.</remarks>
public partial interface IAwaitableMutex : IAwaitableCriticalSection, IDisposable
{
   ///<summary>Returns an <see cref="IAwaitableMutex"/> that synchronizes across all processes and user login sessions on the machine.</summary>
   public static IAwaitableMutex Global(string name, DirectoryInfo directory, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null, Action? onAbandonedMutex = null) =>
      new AwaitableMutex(name, global: true, directory, lockTimeout, waitTimeout, onAbandonedMutex);

   ///<summary>Returns an <see cref="IAwaitableMutex"/> that synchronizes across all processes within a single user login session on the machine.</summary>
   public static IAwaitableMutex Local(string name, DirectoryInfo directory, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null, Action? onAbandonedMutex = null) =>
      new AwaitableMutex(name, global: false, directory, lockTimeout, waitTimeout, onAbandonedMutex);

   ///<summary>True if the mutex synchronizes across all user login sessions on the machine; false if scoped to the current session.</summary>
   bool IsGlobal { get; }
   ///<summary>The system name of the mutex, including the <c>Global\</c> or <c>Local\</c> prefix.</summary>
   string Name { get; }
}
