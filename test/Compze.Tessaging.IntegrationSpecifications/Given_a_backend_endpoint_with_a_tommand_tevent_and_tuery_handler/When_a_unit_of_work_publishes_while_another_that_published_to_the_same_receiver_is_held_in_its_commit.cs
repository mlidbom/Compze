using Compze.Tessaging.IntegrationSpecifications.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.UnitOfWork;

namespace Compze.Tessaging.IntegrationSpecifications.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

///<summary>A first unit of work publishes an exactly-once tevent and is held in its commit, by a participant of its own that waits<br/>
/// as it prepares: its rows are written, and it has yet to commit. A second unit of work publishes a tevent to the same receiver.</summary>
public class When_a_unit_of_work_publishes_while_another_that_published_to_the_same_receiver_is_held_in_its_commit : EndpointHostTestBase
{
   static readonly TimeSpan CommitTimeout = TimeSpan.FromSeconds(15);

   [PCT] public async Task it_commits_while_the_first_is_held_and_both_reach_the_remote_handler()
   {
      var scopes = BackendEndpoint.ServiceLocator.Resolve<IScopeFactory>();
      var firstCommit = new CommitBlockingPrepareParticipant();
      var first = Task.Run(() => scopes.ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyExactlyOnceTevent());
         firstCommit.EnlistInAmbientTransaction();
      }));
      await firstCommit.AwaitBlockedPrepareAsync();

      var second = Task.Run(() => scopes.ExecuteUnitOfWorkAsync(async unitOfWork =>
                                     await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyExactlyOnceTevent())));
      var secondCommittedBeforeFirstRelease = await CompletesWithinAsync(second, CommitTimeout);

      firstCommit.AllowCommit();
      await first.WaitAsync(CommitTimeout);
      await second.WaitAsync(CommitTimeout);
      await MyExactlyOnceTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));

      secondCommittedBeforeFirstRelease.Must().BeTrue();
   }

   static async Task<bool> CompletesWithinAsync(Task task, TimeSpan time)
   {
      try
      {
         await task.WaitAsync(time);
         return true;
      }
      catch(TimeoutException)
      {
         return false;
      }
   }
}
