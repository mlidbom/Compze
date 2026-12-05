using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Specifications.IAwaitableCriticalSection_.Infrastructure;
using Compze.Threading.Testing;
using Xunit;

namespace Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld;

[Collection(nameof(NonParallelCollection))]
public class Cancelling_a_synchronous_condition_wait
{
   [IAwaitableCriticalSectionCancellationMatrix] public void TryAwait_propagates_the_cancellation_from_another_thread()
   {
      using var factory = new IAwaitableCriticalSectionCancellationMatrixAttribute.CancellationFactory<Cancelling_a_synchronous_condition_wait>();
      var section = factory.Create(LockTimeout.Seconds(15), WaitTimeout.Seconds(15));
      using var trigger = factory.CreateCancellationTrigger();
      var expected = factory.ExpectedExceptionType;

      var failure = EveryThreadPoolThreadHeld.Run(() =>
      {
         var waitingThread = Thread.CurrentThread;
         var evaluated = IThreadGate.NewOpen(WaitTimeout.Seconds(15));
         var canceller = TaskCE.RunOnDedicatedThreadAsync(() =>
         {
            evaluated.Await(it => it.Passed > 0);
            using(section.TakeReadLock()) {}
            trigger.Cancel(waitingThread);
         });

         try { return Record.Exception(() => section.TryAwait(Condition, trigger.Token)); }
         finally { canceller.WaitUnwrappingException(); }

         bool Condition()
         {
            evaluated.AwaitPassThrough();
            return false;
         }
      });

      (failure?.GetType()).Must().Be(expected);
   }
}
