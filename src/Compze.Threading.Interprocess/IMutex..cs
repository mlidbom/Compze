namespace Compze.Threading.Interprocess;

///<summary>
/// An <see cref="ICriticalSection"/> implementation backed by a system <see cref="Mutex"/> for cross-process synchronization.
/// Unlike in-process locks, a mutex owns a system resource and must be disposed.
/// </summary>
public partial interface IMutex : ICriticalSection, IDisposable
{
   ///<summary>Returns an <see cref="IMutex"/> that synchronizes across all processes and user login sessions on the machine.</summary>
   ///<remarks>
   /// Every user's processes can take it, on Unix as on Windows. .NET warns that on Unix a mutex shared by processes of users who<br/>
   /// don't trust each other, such as root and a regular user, can be used to escalate privileges: share one only between users<br/>
   /// who trust each other.
   ///</remarks>
   public static IMutex Global(string name, LockTimeout? lockTimeout = null, Action? onAbandonedMutex = null) =>
      new MutexCE(name, global:true, lockTimeout, onAbandonedMutex);

   ///<summary>Returns an <see cref="IMutex"/> that synchronizes across all processes within a single user login session on the machine.</summary>
   public static IMutex Local(string name, LockTimeout? lockTimeout = null, Action? onAbandonedMutex = null) =>
      new MutexCE(name, global:false, lockTimeout, onAbandonedMutex);

   ///<summary>True if the mutex synchronizes across all user login sessions on the machine; false if scoped to the current session.</summary>
   bool IsGlobal { get; }
   ///<summary>The system name of the mutex, including the <c>Global\</c> or <c>Local\</c> prefix.</summary>
   string Name { get; }

   ///<summary>Attempts to acquire the mutex within <paramref name="timeout"/>. Returns null if the timeout expires — pass <see cref="LockTimeout.Zero"/> for an immediate answer. Uses <see cref="ICriticalSectionInfo.LockTimeout"/> if <paramref name="timeout"/> is null.</summary>
   ILock? TryTakeLock(LockTimeout? timeout = null, CancellationToken cancellationToken = default);

   ///<summary>Releases all nesting levels held by the current thread and returns the depth that was released. After this call, no thread holds the mutex. Used by <see cref="IAwaitableMutex"/> to implement condition-wait semantics analogous to <see cref="System.Threading.Monitor.Wait(object)"/>.</summary>
   internal int ReleaseAllNestingLevels();

   ///<summary>Restores the levels a condition wait released on behalf of its caller. If restoration fails, their scopes can only unwind.</summary>
   internal void RestoreCallerLockLevels(int depth, LockTimeout timeout, bool interrupted, CancellationToken waitCancellation);

   ///<summary>True if the current thread holds the mutex, at any nesting depth. <see cref="IAwaitableMutex"/>'s async condition waits assert that it doesn't:<br/>
   /// they can't release, while they wait, a lock their caller holds.</summary>
   internal bool IsHeldByTheCurrentThread { get; }
}
