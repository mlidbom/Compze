using System.Text;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Microsoft.Data.Sqlite;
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

   [PCT] public async Task cancelling_while_another_send_holds_the_receivers_stream_rolls_back_without_delivering_the_tommand()
   {
      var scopes = Sender.ServiceLocator.Resolve<IScopeFactory>();
      await scopes.ExecuteUnitOfWorkAsync(async first =>
      {
         await first.Resolve<IUnitOfWorkTommandSender>().SendAsync(new NumberedExactlyOnceTommand(1));
         using var separateTransaction = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
         using var cancellation = new CancellationTokenSource();
         await InvokingAsync(() => scopes.ExecuteUnitOfWorkAsync(async second =>
         {
            var transaction = Transaction.Current!;
            var blocked = second.Resolve<IUnitOfWorkTommandSender>().SendAsync(new NumberedExactlyOnceTommand(2), cancellation.Token);
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(250));
            var cancelled = await InvokingAsync(() => blocked.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<OperationCanceledException>();
            cancelled.Which.CancellationToken.Must().Be(cancellation.Token);
            transaction.TransactionInformation.Status.Must().Be(TransactionStatus.Aborted);
         })).Must().ThrowAsync<TransactionAbortedException>();
      });

      await SendAsync(3);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1, 3]);
   }

   [PCT] public async Task a_MySql_query_interruption_arriving_as_the_caller_cancels_rolls_back_the_send_with_the_callers_token()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer == SqlLayer.MySql, "This specification interrupts a MySqlConnector command.");
      var connectionString = await Sender.ServiceLocator.Resolve<DbPool.IDbPool>().ConnectionStringForAsync(SendersId.ToString());
      var sender = Sender.ServiceLocator.Resolve<IIndependentTommandSender>();
      var tommand = new NumberedExactlyOnceTommand(1);
      using var cancellation = new CancellationTokenSource();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(connectionString, sql => sql.ContainsOrdinal("_OutboxTessages") && sql.ContainsOrdinal("@SerializedTessage"), afterMatchedSql: true))
      {
         var sending = sender.SendAsync(tommand, cancellation.Token);
         var command = await blocked.AwaitBlockedAsync(TimeSpan.FromSeconds(15));
         //Interrupt the write while the driver's token is live. Cancel the caller as the driver returns its server error to Compze.
         command.Disposed += (_, _) => cancellation.Cancel();
         command.Cancel();
         var failure = await InvokingAsync(() => sending).Must().ThrowAsync<OperationCanceledException>();
         failure.Which.CancellationToken.Must().Be(cancellation.Token);
      }

      //The outbox has already inserted this TessageId when the server reaches the wait. Only a rollback lets the same insert succeed again.
      await sender.SendAsync(tommand);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([1]);
   }

   [PCT] public async Task cancelling_while_an_external_SQLite_writer_holds_the_database_releases_the_send_before_the_writer()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory, "SQLite's native writer lock.");
      var pool = Sender.ServiceLocator.Resolve<DbPool.IDbPool>();
      await using var writer = new SqliteConnection(await pool.ConnectionStringForAsync(SendersId.ToString()));
      await writer.OpenAsync();
      await using(var writerTransaction = await writer.BeginTransactionAsync())
      {
         using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(250));
         var send = Sender.ServiceLocator.Resolve<IIndependentTommandSender>();
         var blocked = Task.Run(() => send.SendAsync(new NumberedExactlyOnceTommand(1), cancellation.Token));
         var cancelled = await InvokingAsync(() => blocked.WaitAsync(TimeSpan.FromSeconds(4))).Must().ThrowAsync<OperationCanceledException>();
         cancelled.Which.CancellationToken.Must().Be(cancellation.Token);
      }

      await SendAsync(2);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([2]);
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
