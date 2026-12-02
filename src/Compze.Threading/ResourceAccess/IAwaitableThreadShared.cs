using Compze.Threading.ResourceAccess._internal;
namespace Compze.Threading.ResourceAccess;

///<summary>An <see cref="IAwaitableShared{TShared}"/> backed by an in-process <see cref="IAwaitableMonitor"/>.</summary>
public interface IAwaitableThreadShared<out TShared> : IAwaitableShared<TShared> where TShared : class
{
   ///<summary>The <see cref="IAwaitableMonitor"/> used to protect access.</summary>
   IAwaitableMonitor Monitor { get; }
}

///<summary>Factory for creating <see cref="IAwaitableThreadShared{TShared}"/> instances.</summary>
public interface IAwaitableThreadShared
{
   ///<summary>Returns a new <see cref="IAwaitableThreadShared{TShared}"/> that protects <paramref name="shared"/> with a new <see cref="IAwaitableMonitor"/>.</summary>
   public static IAwaitableThreadShared<TShared> New<TShared>(TShared shared, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null)
      where TShared : class =>
      new AwaitableThreadShared<TShared>(shared, IAwaitableMonitor.New(lockTimeout, waitTimeout));

   ///<summary>Returns a new <see cref="IAwaitableThreadShared{TShared}"/> that protects <paramref name="shared"/> with the supplied <paramref name="monitor"/>.</summary>
   public static IAwaitableThreadShared<TShared> New<TShared>(TShared shared, IAwaitableMonitor monitor)
      where TShared : class =>
      new AwaitableThreadShared<TShared>(shared, monitor);

   internal class AwaitableThreadShared<TShared>(TShared shared, IAwaitableMonitor monitor) : AwaitableShared<TShared>(shared, monitor), IAwaitableThreadShared<TShared>
      where TShared : class
   {
      public IAwaitableMonitor Monitor { get; } = monitor;
   }
}
