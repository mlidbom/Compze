using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

///<summary>A first unit of work publishes an exactly-once tevent and is held in its commit, by a participant of its own that waits<br/>
/// as it prepares: its rows are written, so it holds the receiver's stream until it commits. A second, asynchronous, unit of work<br/>
/// publishes a tevent to the same receiver: its rows wait for the first to commit.</summary>
public class When_an_async_unit_of_work_publishes_while_another_that_published_to_the_same_receiver_is_held_in_its_commit : EndpointHostTestBase
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   [PCT] public async Task its_caller_gets_back_a_task_still_waiting_for_the_first_and_both_reach_the_remote_handler()
   {
      var scopes = BackendEndPoint.ServiceLocator.Resolve<IScopeFactory>();
      using var theFirstsCommit = new HeldCommit();
      var first = Task.Run(() => scopes.ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyExactlyOnceTevent());
         Transaction.Current!.EnlistVolatile(theFirstsCommit, EnlistmentOptions.None);
      }));
      await theFirstsCommit.Held.Task.WaitAsync(Patience);

      Task? second = null;
      var calling = Task.Factory.StartNew(() => second = scopes.ExecuteUnitOfWorkAsync(async unitOfWork =>
                                                            await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyExactlyOnceTevent())),
                                          CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
      var theCallReturnedWhileTheFirstWasHeld = await ReturnsWithinAsync(calling, TimeSpan.FromSeconds(5));
      //Given the time to complete: one that waits for nothing does in milliseconds. Asked at once, as the call returns, a second unit
      //of work that hadn't finished its round trips yet looked as if it waited, whether it did or not.
      var theSecondWaitedForTheFirst = second is {} theSecond && !await ReturnsWithinAsync(theSecond, TimeSpan.FromSeconds(2));

      theFirstsCommit.Release();
      await first.WaitAsync(Patience);
      await calling.WaitAsync(Patience);
      await second!.WaitAsync(Patience);
      await MyExactlyOnceTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));

      theCallReturnedWhileTheFirstWasHeld.Must().BeTrue();
      theSecondWaitedForTheFirst.Must().BeTrue();
   }

   static async Task<bool> ReturnsWithinAsync(Task call, TimeSpan time)
   {
      try
      {
         await call.WaitAsync(time);
         return true;
      }
      catch(TimeoutException)
      {
         return false;
      }
   }

   ///<summary>A participant that holds its transaction's commit as it prepares, until it is released.</summary>
   sealed class HeldCommit : IEnlistmentNotification, IDisposable
   {
      readonly ManualResetEventSlim _released = new();
      internal TaskCompletionSource Held { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal void Release() => _released.Set();

      public void Prepare(PreparingEnlistment preparingEnlistment)
      {
         Held.TrySetResult();
         _released.Wait(Patience);
         preparingEnlistment.Prepared();
      }

      public void Commit(Enlistment enlistment) => enlistment.Done();
      public void Rollback(Enlistment enlistment) => enlistment.Done();
      public void InDoubt(Enlistment enlistment) => enlistment.Done();
      public void Dispose() => _released.Dispose();
   }
}
