using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_saving_a_tommand_to_the_outbox() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   protected override Task InitializeAsyncInternal() => StartHostAsync();

   [PCT] public async Task the_tommand_sender_and_tevent_publisher_reject_null_before_dispatch()
   {
      await InvokingAsync(() => Sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(null!)).Must().ThrowAsync<ArgumentNullException>();
      await InvokingAsync(() => Sender.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(null!)).Must().ThrowAsync<ArgumentNullException>();
   }

   [PCT] public async Task a_send_while_another_unit_of_work_that_sent_to_the_same_receiver_has_yet_to_commit_is_not_held_up_and_the_receiver_handles_them_in_commit_order()
   {
      await Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async first =>
      {
         await first.Resolve<IUnitOfWorkTommandSender>().SendAsync(new NumberedExactlyOnceTommand(1));
         using var separateTransaction = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
         await Sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new NumberedExactlyOnceTommand(2)).WaitAsync(TimeSpan.FromSeconds(10));
      });

      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([2, 1]);
   }

   [PCT] public async Task a_send_cancelled_before_it_returns_rolls_back_without_delivering_the_tommand()
   {
      using var cancellation = new CancellationTokenSource();
      await cancellation.CancelAsync();
      var cancelled = await InvokingAsync(() => Sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new NumberedExactlyOnceTommand(1), cancellation.Token)).Must().ThrowAsync<OperationCanceledException>();
      cancelled.Which.CancellationToken.Must().Be(cancellation.Token);

      await SendAsync(2);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([2]);
   }

   [PCT] public async Task a_unit_of_work_whose_outbox_write_fails_fails_its_commit_and_delivers_none_of_its_tommands()
   {
      var sentBefore = new NumberedExactlyOnceTommand(1);
      await Sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(sentBefore);

      //The outbox has a row for this tommand already: writing another for it fails, as the unit of work prepares to commit.
      await InvokingAsync(() => Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(new NumberedExactlyOnceTommand(2));
         await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(sentBefore);
      })).Must().ThrowAsync<TransactionAbortedException>();

      await SendAsync(3);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1, 3]);
   }

   [PCT] public async Task delivery_uses_the_representation_saved_at_send_even_if_the_object_changes_before_commit()
   {
      var tommand = new NumberedExactlyOnceTommand(1);
      await Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand);
         tommand.Number = 2;
      });
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1]);
   }
}
