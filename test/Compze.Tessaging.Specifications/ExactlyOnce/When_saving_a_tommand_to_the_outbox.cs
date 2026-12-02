using System.Text;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_saving_a_tommand_to_the_outbox() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   protected override Task InitializeAsyncInternal() => StartHostAsync();

   [PCT] public async Task the_tommand_sender_and_tevent_publisher_reject_null_before_dispatch()
   {
      await InvokingAsync(() => Sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(null!)).Must().ThrowAsync<ArgumentNullException>();
      await InvokingAsync(() => Sender.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(null!)).Must().ThrowAsync<ArgumentNullException>();
   }

   [PCT] public async Task delivery_uses_the_representation_saved_at_send_even_if_the_object_changes_before_commit()
   {
      var tommand = new NumberedExactlyOnceTommand(1);
      await Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand);
         tommand.Number = 2;
      });
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1]);
   }

   [PCT] public async Task a_serialized_body_that_cannot_be_encoded_in_UTF8_aborts_the_sending_transaction()
   {
      Xunit.Assert.SkipWhen(TestEnv.Serializer != Serializer.Newtonsoft, "Newtonsoft preserves the incomplete UTF-16 character in its serialized body.");
      var tommand = new NumberedExactlyOnceTommand(1) { Note = char.ConvertFromUtf32(0x1F642)[..1] };
      using var rollbackOnly = new TransactionScope(TransactionScopeOption.RequiresNew, new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled);
      var transaction = Transaction.Current!;
      var failure = (await InvokingAsync(() => Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(
         unitOfWork => unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand))).Must().ThrowAsync<InvalidDataException>()).Which;
      (failure.InnerException is EncoderFallbackException).Must().BeTrue();
      failure.Message.Must().Contain(tommand.Id.ToString());
      transaction.TransactionInformation.Status.Must().Be(TransactionStatus.Aborted);
   }
}
