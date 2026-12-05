using Compze.Threading.Interprocess._private;

namespace Compze.Threading.Interprocess;

/// <summary>
/// An <see cref="IAwaitableCriticalSection"/> backed by a system <see cref="Mutex"/> for cross-process synchronization.
/// Uses an <see cref="InterprocessChangeCounter"/> to avoid evaluating the user condition on every poll interval.
/// The condition is only evaluated when the counter changes (i.e., an update lock was released).
/// Waiters poll for such changes eagerly as a wait starts, and back off as it grows, to at most 50 milliseconds apart: a trade of signal-detection latency against power draw.
/// Must be disposed to release the underlying OS handle.
/// </summary>
///<remarks>The cancellation and lock restoration guarantees of <see cref="IAwaitableCriticalSection"/> apply across processes.</remarks>
public partial interface IAwaitableMutex : IAwaitableCriticalSection, IDisposable
{
   //review-naming: file, the parameter of every factory of a primitive whose identity is a file: IAwaitableMutex.Global,
   //   IAwaitableProcessShared.Global, IInterprocessObject.NewGlobal and IProcessLock.New.

   ///<summary>Returns the <see cref="IAwaitableMutex"/> whose identity is <paramref name="file"/>, which synchronizes every process on the machine,<br/>
   /// whichever user's and in whichever login session, that opens one over the same file. The file is where the mutex keeps its signal, which<br/>
   /// waiters poll; its folder must exist. Different files are different mutexes.</summary>
   ///<remarks>Two spellings of one path, such as a relative one and an absolute one, or on Windows one in capitals, are one file. Another path to<br/>
   /// the same file, through a link, a junction or a short 8.3 name, is another mutex.</remarks>
   ///<remarks>There is no variant scoped to a login session: every process that can reach the file shares it, so its lock must reach them all.<br/>
   /// Who can share the mutex is who can open its file. Any process on the machine can take the system mutex that is its lock, though, so a<br/>
   /// process of another user can stall those who share it: keep a mutex that must not be stalled so where only users who trust each other run.</remarks>
   public static IAwaitableMutex Global(FileInfo file, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null, Action? onAbandonedMutex = null) =>
      new AwaitableMutex(file, lockTimeout, waitTimeout, onAbandonedMutex);
}
