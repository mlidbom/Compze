using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;

using Compze.Tests.Infrastructure;
using Compze.Threading.Interprocess;
using Compze.Threading.Specifications.ICriticalSection_.Infrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Testing;
using Compze.xUnitBDD;
using Xunit;
using static Compze.Must.MustActions;

// ReSharper disable AccessToDisposedClosure

namespace Compze.Threading.Specifications.IMutex_;

///<summary>IMutex-specific specifications. ICriticalSection contract behavior (mutual exclusion, reentrancy, Locked, etc.) is tested in ICriticalSection_specification via [ICriticalSectionMatrix].</summary>
[Collection(nameof(NonParallelCollection))]
public class MutexCE_specification : UniversalTestBase
{
   ///<summary>The mutex name for a specification that takes the lock, made unique to this test process. Global names are<br/>
   /// machine-wide and Local ones are shared by the whole logon session, so with a fixed name the same specification running<br/>
   /// in another checkout at the same moment would contend for the same mutex.</summary>
   static string UniqueToThisProcess(string name) => $"{name}.P{Environment.ProcessId}";

   public class Global : MutexCE_specification
   {
      [XF] public void throws_ArgumentException_when_name_contains_backslash() =>
         Invoking(() => IMutex.Global(@"name\with\backslash")).Must().Throw<ArgumentException>();

      [XF] public void succeeds_with_a_simple_name()
      {
         using var mutex = IMutex.Global("MutexCE_specification.Global.simple_name");
         mutex.Must().NotBeNull();
      }

      [XF] public void IsGlobal_is_true()
      {
         using var mutex = IMutex.Global("MutexCE_specification.Global.IsGlobal");
         mutex.IsGlobal.Must().BeTrue();
      }

      [XF] public void Name_is_prefixed_with_Global()
      {
         using var mutex = IMutex.Global("MutexCE_specification.Global.Name");
         mutex.Name.Must().Be(@"Global\MutexCE_specification.Global.Name");
      }

      [XF] public void LockTimeout_defaults_to_LockTimeout_Default()
      {
         using var mutex = IMutex.Global("MutexCE_specification.Global.LockTimeout_default");
         mutex.LockTimeout.Must().Be(LockTimeout.Default);
      }

      [XF] public void LockTimeout_returns_the_timeout_specified_at_creation()
      {
         using var mutex = IMutex.Global("MutexCE_specification.Global.LockTimeout_custom", LockTimeout.Seconds(7));
         mutex.LockTimeout.Must().Be(LockTimeout.Seconds(7));
      }

      ///<summary>
      /// A .NET named mutex opened for every user and session is the one every user's processes share. Since .NET 11 a named mutex<br/>
      /// on Unix is scoped to its user unless told otherwise, and a mutex scoped so is another mutex than one of the same name for<br/>
      /// every user.
      ///</summary>
      [XF] public void its_lock_keeps_a_dotNET_named_mutex_of_its_name_for_every_user_and_session_from_being_taken()
      {
         using var mutex = IMutex.Global(UniqueToThisProcess("MutexCE_specification.Global.every_user"));
         using var heldLock = mutex.TakeLock();
         using var mutexForEveryUser = new Mutex(initiallyOwned: false, mutex.Name, new NamedWaitHandleOptions { CurrentUserOnly = false, CurrentSessionOnly = false });
         CanBeTakenOnAnotherThread(mutexForEveryUser).Must().BeFalse();
      }

      static bool CanBeTakenOnAnotherThread(Mutex mutex)
      {
         var taken = false;
         var thread = new Thread(() =>
         {
            taken = mutex.WaitOne(TimeSpan.Zero);
            if(taken) mutex.ReleaseMutex();
         });
         thread.Start();
         thread.Join();
         return taken;
      }
   }

   public class LocalNamed : MutexCE_specification
   {
      [XF] public void throws_ArgumentException_when_name_contains_backslash() =>
         Invoking(() => IMutex.Local(@"name\with\backslash")).Must().Throw<ArgumentException>();

      [XF] public void succeeds_with_a_simple_name()
      {
         using var mutex = IMutex.Local("MutexCE_specification.LocalNamed.simple_name");
         mutex.Must().NotBeNull();
      }

      [XF] public void IsGlobal_is_false()
      {
         using var mutex = IMutex.Local("MutexCE_specification.LocalNamed.IsGlobal");
         mutex.IsGlobal.Must().BeFalse();
      }

      [XF] public void Name_is_prefixed_with_Local()
      {
         using var mutex = IMutex.Local("MutexCE_specification.LocalNamed.Name");
         mutex.Name.Must().Be(@"Local\MutexCE_specification.LocalNamed.Name");
      }

      [XF] public void LockTimeout_defaults_to_LockTimeout_Default()
      {
         using var mutex = IMutex.Local("MutexCE_specification.LocalNamed.LockTimeout_default");
         mutex.LockTimeout.Must().Be(LockTimeout.Default);
      }

      [XF] public void LockTimeout_returns_the_timeout_specified_at_creation()
      {
         using var mutex = IMutex.Local("MutexCE_specification.LocalNamed.LockTimeout_custom", LockTimeout.Seconds(7));
         mutex.LockTimeout.Must().Be(LockTimeout.Seconds(7));
      }
   }

   public class Locked_with_onAbandonedMutex_callback : MutexCE_specification
   {
      [XF] public void does_not_invoke_callback_when_mutex_is_not_abandoned()
      {
         var callbackInvoked = false;
         using var mutex = IMutex.Global(UniqueToThisProcess("MutexCE_specification.onAbandoned.not_invoked"), onAbandonedMutex: () => callbackInvoked = true);
         mutex.Locked(() => 0);
         callbackInvoked.Must().BeFalse();
      }

      [XF] public void invokes_callback_when_acquiring_an_abandoned_mutex()
      {
         var callbackInvoked = false;
         using var mutex = IMutex.Global(UniqueToThisProcess("MutexCE_specification.onAbandoned.invoked"), onAbandonedMutex: () => callbackInvoked = true);

         mutex.Abandon();
         mutex.TakeLock().Dispose();

         callbackInvoked.Must().BeTrue();
      }

      [XF] public async Task a_failed_abandonment_callback_propagates_its_exception_and_releases_the_native_mutex()
      {
         var callbackFailure = new InvalidOperationException("The abandonment callback failed.");
         using var mutex = IMutex.Local(Guid.NewGuid().ToString("N"), onAbandonedMutex: () => throw callbackFailure);
         mutex.Abandon();

         var acquiringThreadStaysAlive = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
         var acquiring = TaskCE.RunOnDedicatedThreadAsync(() =>
         {
            var failure = Record.Exception(() => mutex.TakeLock().Dispose());
            acquiringThreadStaysAlive.AwaitPassThrough();
            return failure;
         });
         try
         {
            await acquiringThreadStaysAlive.AwaitQueueLengthEqualToAsync(1);
            using var acquired = mutex.TryTakeLock(LockTimeout.Zero);
            acquired.Must().NotBeNull();
         }
         finally
         {
            acquiringThreadStaysAlive.Open();
            Assert.Same(callbackFailure, await acquiring);
         }
      }

      [XF] public void acquires_the_lock_successfully_after_abandonment()
      {
         using var mutex = IMutex.Global(UniqueToThisProcess("MutexCE_specification.onAbandoned.acquires_lock"));

         mutex.Abandon();

         var lockHandle = mutex.TakeLock();
         lockHandle.Must().NotBeNull();
         lockHandle.Dispose();
      }

      [XF] public async Task invokes_callback_when_mutex_is_abandoned_while_waiting_for_it()
      {
         var callbackInvoked = false;
         using var mutex = IMutex.Global(UniqueToThisProcess("MutexCE_specification.onAbandoned.invoked_while_waiting"), onAbandonedMutex: () => callbackInvoked = true);

         var triggerAbandonment = mutex.HoldLockUntilAbandoned();

         await using(var runner = TestingTaskRunner.WithTimeout(30.Seconds()))
         {
            runner.Start(() => mutex.TakeLock().Dispose());

            SpinWait.SpinUntil(() => mutex.ContentionCount > 0, 10.Seconds());

            triggerAbandonment();
         }

         callbackInvoked.Must().BeTrue();
      }
   }

   public class TryTakeLock : MutexCE_specification
   {
      [XF] public void returns_a_lock_immediately_when_the_mutex_is_free()
      {
         using var mutex = IMutex.Global(UniqueToThisProcess("MutexCE_specification.TryTakeLock.free"));
         var lockHandle = mutex.TryTakeLock(LockTimeout.Zero);
         lockHandle.Must().NotBeNull();
         lockHandle!.Dispose();
      }

      [XF] public async Task returns_null_immediately_while_another_instance_holds_the_mutex_and_a_lock_once_it_is_released()
      {
         var name = UniqueToThisProcess("MutexCE_specification.TryTakeLock.held");
         using var holdingMutex = IMutex.Global(name);
         using var tryingMutex = IMutex.Global(name);

         var insideLock = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "insideLock");
         await using(var runner = TestingTaskRunner.WithTimeout(30.Seconds()))
         {
            runner.Start(() => holdingMutex.Locked(insideLock.AwaitPassThrough));

            (await insideLock.TryAwaitQueueLengthEqualToAsync(1)).Must().BeTrue();
            tryingMutex.TryTakeLock(LockTimeout.Zero).Must().BeNull();

            insideLock.Open();
         }

         var lockHandle = tryingMutex.TryTakeLock(LockTimeout.Zero);
         lockHandle.Must().NotBeNull();
         lockHandle!.Dispose();
      }
   }

   public new class Dispose : MutexCE_specification
   {
      [XF] public void can_be_disposed_without_error()
      {
         var mutex = IMutex.Global("MutexCE_specification.Dispose.no_error");
         mutex.Dispose();
      }

      [XF] public void calling_Locked_after_Dispose_throws()
      {
         var mutex = IMutex.Global("MutexCE_specification.Dispose.Locked_after_Dispose");
         mutex.Dispose();
         Invoking(() => mutex.Locked(() => 0)).Must().Throw<ObjectDisposedException>();
      }
   }

   public class Two_IMutex_instances_with_the_same_Global_name : MutexCE_specification
   {
      [XF] public void synchronize_with_each_other()
      {
         var name = UniqueToThisProcess("MutexCE_specification.SameName.synchronize");
         using var mutex1 = IMutex.Global(name);
         using var mutex2 = IMutex.Global(name);

         var insideMutex = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "insideMutex");

         using var runner = TestingTaskRunner.WithTimeout(30.Seconds());
         runner.Start(
            () => mutex1.Locked(insideMutex.AwaitPassThrough),
            () => mutex2.Locked(insideMutex.AwaitPassThrough));

         insideMutex.TryAwaitQueueLengthEqualTo(1).Must().BeTrue();

         insideMutex.TryAwaitQueueLengthEqualTo(2, WaitTimeout.Milliseconds(50)).Must().BeFalse();

         insideMutex.Open();

         // Both threads pass through — the second was unblocked once the first released the mutex
         insideMutex.AwaitPassedThroughCountEqualTo(2);
      }
   }

   public class Two_IMutex_instances_with_the_same_Local_name : MutexCE_specification
   {
      [XF] public void synchronize_with_each_other()
      {
         var name = UniqueToThisProcess("MutexCE_specification.SameName.Local.synchronize");
         using var mutex1 = IMutex.Local(name);
         using var mutex2 = IMutex.Local(name);

         var insideMutex = IThreadGate.NewClosed(WaitTimeout.Seconds(30), "insideMutex");

         using var runner = TestingTaskRunner.WithTimeout(30.Seconds());
         runner.Start(
            () => mutex1.Locked(insideMutex.AwaitPassThrough),
            () => mutex2.Locked(insideMutex.AwaitPassThrough));

         insideMutex.TryAwaitQueueLengthEqualTo(1).Must().BeTrue();

         insideMutex.TryAwaitQueueLengthEqualTo(2, WaitTimeout.Milliseconds(50)).Must().BeFalse();

         insideMutex.Open();

         insideMutex.AwaitPassedThroughCountEqualTo(2);
      }
   }
}
