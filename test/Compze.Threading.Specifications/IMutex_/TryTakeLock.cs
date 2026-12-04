using Compze.Internals.SystemCE;
using Compze.Must;
using Compze.Threading.Specifications.IMutex_.Infrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications.IMutex_;

[Collection(nameof(NonParallelCollection))]
public class TryTakeLock
{
   [MutexScopeMatrix] public void returns_a_lock_immediately_when_the_mutex_is_free()
   {
      using var mutex = MutexScopeMatrixAttribute.Current.OpenMutex(Guid.NewGuid().ToString());
      var lockHandle = mutex.TryTakeLock(LockTimeout.Zero);
      lockHandle.Must().NotBeNull();
      lockHandle!.Dispose();
   }

   [MutexScopeMatrix] public async Task returns_null_immediately_while_another_instance_holds_the_mutex_and_a_lock_once_it_is_released()
   {
      var name = Guid.NewGuid().ToString();
      using var holdingMutex = MutexScopeMatrixAttribute.Current.OpenMutex(name);
      using var tryingMutex = MutexScopeMatrixAttribute.Current.OpenMutex(name);

      var insideLock = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "insideLock");
      await using(var runner = TestingTaskRunner.WithTimeout(30.Seconds()))
      {
         runner.Start(() => holdingMutex.Locked(insideLock.AwaitPassThrough));

         (await insideLock.TryAwaitQueueLengthEqualToAsync(1)).Must().BeTrue();
         try
         {
            using var attempt = tryingMutex.TryTakeLock(LockTimeout.Zero);
            attempt.Must().BeNull();
         }
         finally { insideLock.Open(); }
      }

      var lockHandle = tryingMutex.TryTakeLock(LockTimeout.Zero);
      lockHandle.Must().NotBeNull();
      lockHandle!.Dispose();
   }
}
