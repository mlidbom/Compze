using Compze.Threading.ResourceAccess;

using Compze.Threading.ResourceAccess._internal;
namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>Factory for creating <see cref="IAwaitableProcessShared{TShared}"/> instances that protect a shared object with a cross-process <see cref="IAwaitableMutex"/>.
///<para><b>NOTE:</b> The shared object is NOT shared across processes — each process holds its own instance in its own memory space.
/// The mutex coordinates <em>timing</em> so only one process enters the critical section at a time.
/// This is useful for protecting access to an external resource (file, port, database) rather than for sharing data between processes.
/// For genuine cross-process shared state, use <see cref="IInterprocessObject{T}"/> instead.</para>
///</summary>
public interface IAwaitableProcessShared
{
#pragma warning disable CA2000 // Mutex ownership transfers to AwaitableProcessShared which disposes it
   ///<summary>Returns a new <see cref="IAwaitableProcessShared{TShared}"/> whose <see cref="IAwaitableProcessShared{TShared}.Mutex"/> is the<br/>
   /// <see cref="IAwaitableMutex"/> whose identity is <paramref name="file"/>: see <see cref="IAwaitableMutex.Global"/>.</summary>
   public static IAwaitableProcessShared<TShared> Global<TShared>(FileInfo file, TShared shared, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null, Action? onAbandonedMutex = null)
      where TShared : class =>
      new AwaitableProcessShared<TShared>(shared, IAwaitableMutex.Global(file, lockTimeout, waitTimeout, onAbandonedMutex));
#pragma warning restore CA2000

   internal class AwaitableProcessShared<TShared>(TShared shared, IAwaitableMutex mutex) : AwaitableShared<TShared>(shared, mutex), IAwaitableProcessShared<TShared>
      where TShared : class
   {
      public IAwaitableMutex Mutex { get; } = mutex;
      public void Dispose() => Mutex.Dispose();
   }
}

///<summary>An <see cref="IAwaitableShared{TShared}"/> backed by a cross-process <see cref="IAwaitableMutex"/>.</summary>
public interface IAwaitableProcessShared<out TShared> : IAwaitableShared<TShared>, IDisposable where TShared : class
{
   ///<summary>The <see cref="IAwaitableMutex"/> used to protect access.</summary>
   IAwaitableMutex Mutex { get; }
}
