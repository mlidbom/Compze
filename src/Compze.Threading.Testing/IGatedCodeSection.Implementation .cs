using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.Threading.Testing;

public partial interface IGatedCodeSection
{
   private class Implementation : IGatedCodeSection
   {
      readonly IAwaitableMonitor _sharedLock;

      public IThreadGate EntranceGate { get; }
      public IThreadGate ExitGate { get; }

      internal Implementation(WaitTimeout timeout, string name)
      {
         _sharedLock = IAwaitableMonitor.New(LockTimeout.Default, timeout);
         EntranceGate = IThreadGate.NewClosed(timeout, _sharedLock, $"{name}.Entrance");
         ExitGate = IThreadGate.NewClosed(timeout, _sharedLock, $"{name}.Exit");
      }

      public TReturn Execute<TReturn>(Func<TReturn> func, CancellationToken cancellationToken = default)
      {
         EntranceGate.AwaitPassThrough(cancellationToken);
         try
         {
            return func();
         }
         finally
         {
            ExitGate.AwaitPassThrough(cancellationToken);
         }
      }

      public async Task<TReturn> ExecuteAsync<TReturn>(Func<Task<TReturn>> func, CancellationToken cancellationToken = default)
      {
         await EntranceGate.AwaitPassThroughAsync(cancellationToken).caf();
         try
         {
            return await func().caf();
         }
         finally
         {
            await ExitGate.AwaitPassThroughAsync(cancellationToken).caf();
         }
      }

      public TReturn ExecuteWithExclusiveLock<TReturn>(Func<IGatedCodeSection, TReturn> action, CancellationToken cancellationToken = default) => _sharedLock.Update(() => action(this), cancellationToken);
   }
}
