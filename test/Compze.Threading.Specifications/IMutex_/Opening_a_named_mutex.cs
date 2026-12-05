using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Threading.Specifications.ICriticalSection_.Infrastructure;
using Compze.Threading.Specifications.IMutex_.Infrastructure;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Threading.Testing;
using Compze.xUnitMatrix;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Threading.Specifications.IMutex_;

[Collection(nameof(NonParallelCollection))]
public class Opening_a_named_mutex : UniversalTestBase
{
   readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();

   NamedMutex Open(Action? onAbandonedMutex = null) => NamedMutexMatrixAttribute.Open(_directory.Name, _directory, onAbandonedMutex);

   protected override void DisposeInternal() => _directory.Delete(recursive: true);

   [NamedMutexMatrix] public void a_backslash_in_the_name_throws_ArgumentException_and_leaves_the_directory_free_to_delete()
   {
      var directory = _directory.CreateSubdirectory("rejected");
      Invoking(() => NamedMutexMatrixAttribute.Open(@"name\with\backslash", directory).Dispose()).Must().Throw<ArgumentException>();
      directory.Delete(recursive: true);
   }

   [NamedMutexMatrix] public void Name_is_the_supplied_name_prefixed_with_its_scope()
   {
      using var mutex = Open();
      mutex.Name.Must().Be($@"{NamedMutexMatrixAttribute.Scope}\{_directory.Name}");
   }

   [NamedMutexMatrix] public void IsGlobal_reports_whether_the_mutex_was_opened_in_global_scope()
   {
      using var mutex = Open();
      mutex.IsGlobal.Must().Be(NamedMutexMatrixAttribute.Scope == MutexScope.Global);
   }

   [NamedMutexMatrix] public void taking_the_lock_after_disposal_throws_ObjectDisposedException()
   {
      var mutex = Open();
      mutex.Dispose();
      Invoking(() => mutex.TakeLock().Dispose()).Must().Throw<ObjectDisposedException>();
   }

   [NamedMutexMatrix] public void another_instance_with_the_same_name_enters_after_the_first_releases_the_lock()
   {
      using var holder = Open();
      using var contender = Open();
      var entered = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
      using var runner = TestingTaskRunner.WithTimeout(30.Seconds());
      using(holder.TakeLock())
      {
         runner.Start(() => { using(contender.TakeLock()) entered.AwaitPassThrough(); });
         SpinWait.SpinUntil(() => contender.Info.ContentionCount > 0, 10.Seconds()).Must().BeTrue();
         entered.PassedThrough.Count.Must().Be(0);
      }

      entered.AwaitPassedThroughCountEqualTo(1);
   }

   ///<summary>
   /// A .NET named mutex opened for every user and session is the one every user's processes share. Since .NET 11 a named mutex<br/>
   /// on Unix is scoped to its user unless told otherwise, and a mutex scoped so is another mutex than one of the same name for<br/>
   /// every user.
   ///</summary>
   [NamedMutexMatrix, Skip<MutexScope>(MutexScope.Local, "Only a global mutex spans every user and session.")] public void its_lock_keeps_a_dotNET_named_mutex_of_its_name_for_every_user_and_session_from_being_taken()
   {
      using var mutex = Open();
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

   public class with_an_abandonment_callback : Opening_a_named_mutex
   {
      [NamedMutexMatrix] public void taking_an_unabandoned_mutex_leaves_the_callback_uninvoked()
      {
         var called = false;
         using var mutex = Open(() => called = true);
         mutex.TakeLock().Dispose();
         called.Must().BeFalse();
      }

      [NamedMutexMatrix] public void taking_an_already_abandoned_mutex_invokes_the_callback()
      {
         var called = false;
         using var mutex = Open(() => called = true);
         using var other = NamedMutexMatrixAttribute.Scope.OpenMutex(_directory.Name);
         other.Abandon();
         mutex.TakeLock().Dispose();
         called.Must().BeTrue();
      }

      [NamedMutexMatrix] public void a_waiter_acquires_the_mutex_and_invokes_the_callback_when_the_holder_dies()
      {
         var called = false;
         using var mutex = Open(() => called = true);
         using var holder = NamedMutexMatrixAttribute.Scope.OpenMutex(_directory.Name);
         var abandon = holder.HoldLockUntilAbandoned();
         using(var runner = TestingTaskRunner.WithTimeout(30.Seconds()))
         {
            runner.Start(() => mutex.TakeLock().Dispose());
            try { SpinWait.SpinUntil(() => mutex.Info.ContentionCount > 0, 10.Seconds()).Must().BeTrue(); }
            finally { abandon(); }
         }

         called.Must().BeTrue();
      }

      [NamedMutexMatrix] public async Task a_failed_callback_propagates_its_exception_and_releases_the_mutex()
      {
         var callbackFailure = new InvalidOperationException("The abandonment callback failed.");
         using var mutex = Open(() => throw callbackFailure);
         using var other = NamedMutexMatrixAttribute.Scope.OpenMutex(_directory.Name);
         other.Abandon();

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
            using var acquired = other.TryTakeLock(LockTimeout.Zero);
            acquired.Must().NotBeNull();
         }
         finally
         {
            acquiringThreadStaysAlive.Open();
            Assert.Same(callbackFailure, await acquiring);
         }
      }
   }

   [NamedMutexMatrix] public void taking_an_abandoned_mutex_without_a_callback_succeeds()
   {
      using var mutex = Open();
      using var other = NamedMutexMatrixAttribute.Scope.OpenMutex(_directory.Name);
      other.Abandon();
      mutex.TakeLock().Dispose();
   }
}
