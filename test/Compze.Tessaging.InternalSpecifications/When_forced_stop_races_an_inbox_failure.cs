using System.Collections.Concurrent;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.Transport;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

namespace Compze.Tessaging.InternalSpecifications;

public partial class When_forced_stop_races_an_inbox_failure
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

   [PCT] public Task a_stop_before_the_failed_handling_attempt_write_preserves_the_previous_history_and_recovery_order() => RunAsync(stopBeforeRecording: true);
   [PCT] public Task a_stop_before_the_terminal_marks_turn_preserves_the_failed_handling_attempt_and_recovery_order() => RunAsync(stopBeforeRecording: false);

   [PCT] public async Task a_handling_commit_whose_acknowledgement_was_lost_cannot_acquire_a_failed_handling_attempt_or_terminal_mark()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var endpoint = host.RegisterEndpoint(new Receiver());
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await sql.InitAsync();
      var tommand = new PersistentlyFailingTommand();
      await AdmitAsync(endpoint, sql, tommand, new EndpointId(Guid.NewGuid()), 1);
      (await sql.DeleteHandledAsync(tommand.Id, CancellationToken.None)).Must().Be(1);

      (await sql.RecordFailedHandlingAttemptAsync(tommand.Id, "", "Commit acknowledgement lost", nameof(IOException), TimeSpan.Zero, CancellationToken.None)).Must().Be(0);
      (await sql.MarkAsFailedAsync(tommand.Id, endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType()), null, DateTime.UtcNow, CancellationToken.None)).Must().Be(0);
      (await sql.GetUnhandledTessagesAsync(CancellationToken.None)).Must().BeEmpty();
   }

   [PCT] public async Task recovery_waits_for_an_uncertain_failure_write_and_reads_only_the_committed_state()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var endpoint = host.RegisterEndpoint(new Receiver());
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      var storage = endpoint.ServiceLocator.Resolve<Inbox.ITessageStorage>();
      await sql.InitAsync();
      var tommand = new PersistentlyFailingTommand();
      await AdmitAsync(endpoint, sql, tommand, new EndpointId(Guid.NewGuid()), 1);
      var mark = new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
      await DecideAsync(commit: false, markFailed: true);
      await DecideAsync(commit: true, markFailed: false);
      await DecideAsync(commit: true, markFailed: true);

      async Task DecideAsync(bool commit, bool markFailed)
      {
         var written = NewSignal();
         var decide = NewSignal();
         var writer = Task.Run(async () =>
         {
            using var transaction = new TransactionScope(TransactionScopeOption.RequiresNew,
               new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled);
            (await sql.RecordFailedHandlingAttemptAsync(tommand.Id, "", "Failed handling attempt", nameof(InvalidOperationException), TimeSpan.Zero, CancellationToken.None)).Must().Be(1);
            if(markFailed) (await sql.MarkAsFailedAsync(tommand.Id, endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType()), null, mark, CancellationToken.None)).Must().Be(1);
            written.SetResult();
            await decide.Task.WaitAsync(TestTimeout);
            if(commit) transaction.Complete();
         });
         await written.Task.WaitAsync(TestTimeout);
         var reading = NewSignal();
         var read = Task.Run(() =>
         {
            reading.SetResult();
            return storage.GetUnhandledTessagesAsync(CancellationToken.None);
         });
         try
         {
            await reading.Task.WaitAsync(TestTimeout);
            (await read.CompletesWithinAsync(TimeSpan.FromMilliseconds(100))).Must().BeFalse();
         }
         finally { decide.TrySetResult(); }
         await writer.WaitAsync(TestTimeout);
         var backlog = await read.WaitAsync(TestTimeout);
         if(commit && markFailed) backlog.Must().BeEmpty();
         else backlog.Single().FailedHandlingAttempts.Must().Be(commit ? 1 : 0);
      }
   }

   [PCT] public async Task a_writer_that_locks_the_recovered_head_after_the_scan_cannot_make_handling_skip_it()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var endpoint = host.RegisterEndpoint(new Receiver());
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await sql.InitAsync();
      var head = new PersistentlyFailingTommand();
      await AdmitAsync(endpoint, sql, head, new EndpointId(Guid.NewGuid()), 1);
      (await sql.GetUnhandledTessagesAsync(CancellationToken.None)).Single().TessageId.Must().Be(head.Id);

      var locked = NewSignal();
      var release = NewSignal();
      var retiringWriter = Task.Run(async () =>
      {
         using var rollback = new TransactionScope(TransactionScopeOption.RequiresNew,
            new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled);
         (await sql.RecordFailedHandlingAttemptAsync(head.Id, "", "Failed handling attempt", nameof(IOException), TimeSpan.Zero, CancellationToken.None)).Must().Be(1);
         locked.SetResult();
         await release.Task.WaitAsync(TestTimeout);
      });
      await locked.Task.WaitAsync(TestTimeout);
      var claiming = NewSignal();
      var claim = Task.Run(async () =>
      {
         using var handling = new TransactionScope(TransactionScopeOption.RequiresNew,
            new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled);
         claiming.SetResult();
         return await sql.TryClaimForHandlingAsync(head.Id, CancellationToken.None);
      });
      try
      {
         await claiming.Task.WaitAsync(TestTimeout);
         (await claim.CompletesWithinAsync(TimeSpan.FromMilliseconds(100))).Must().BeFalse();
      }
      finally { release.TrySetResult(); }
      await retiringWriter.WaitAsync(TestTimeout);
      (await claim.WaitAsync(TestTimeout)).Must().BeTrue();
   }

   static async Task RunAsync(bool stopBeforeRecording)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      await using var host = CurrentTestsEndpointHost.Create(root);
      using var readException = new ManualResetEventSlim();
      var readingException = NewSignal();
      var receiver = new Receiver();
      var endpoint = host.RegisterEndpoint(receiver);
      var first = new PersistentlyFailingTommand();
      var second = new PersistentlyFailingTommand();
      //Two admitted rows from the same sender. The recovery scan must enqueue the second behind the first.
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await sql.InitAsync();
      var sender = new EndpointId(Guid.NewGuid());
      await AdmitAsync(endpoint, sql, first, sender, 1);
      await AdmitAsync(endpoint, sql, second, sender, 2);
      receiver.Failure = stopBeforeRecording ? new BlockingMessageException(readingException, readException) : new InvalidOperationException("Failed handling attempt");
      await host.StartAsync();
      var token = await receiver.Entered.Task.WaitAsync(TestTimeout);
      var stoppedHandling = NewSignal();
      using var observeStop = token.Register(() => stoppedHandling.TrySetResult());
      var endRetry = NewSignal();
      Task retry = Task.CompletedTask;
      try
      {
         if(!stopBeforeRecording)
         {
            //An administrative retry owns the turn. Use the real engine here to hold it throughout the
            //failed handling attempt, without depending on which database or observer thread gets scheduled first.
            var enteredRetry = NewSignal();
            retry = endpoint.ServiceLocator.Resolve<Inbox.HandlerExecutionEngine>().RetryExclusivelyAsync(TessageId.New(), _ =>
            {
               enteredRetry.SetResult();
               return endRetry.Task;
            }, CancellationToken.None);
            await enteredRetry.Task.WaitAsync(TestTimeout);
         }
         receiver.Release.TrySetResult();
         await (stopBeforeRecording ? readingException.Task : receiver.Recorded.Task).WaitAsync(TestTimeout);
         var stopping = endpoint.StopAsync(new CancellationToken(canceled: true));
         await stoppedHandling.Task.WaitAsync(TestTimeout);
         readException.Set();
         endRetry.TrySetResult();
         await stopping.WaitAsync(TestTimeout);
      }
      finally
      {
         receiver.Release.TrySetResult();
         readException.Set();
         endRetry.TrySetResult();
         await retry.WaitAsync(TestTimeout);
      }

      var rows = await sql.GetUnhandledTessagesAsync(CancellationToken.None);
      rows.Select(row => row.TessageId).Must().SequenceEqual([first.Id, second.Id]);
      rows[0].FailedHandlingAttempts.Must().Be(stopBeforeRecording ? 0 : 1);
      (await sql.GetFailedTessagesAsync(FailedTessagesQuery.Page(FailedTessagesCursor.First, 10), CancellationToken.None)).Must().BeEmpty();
      await host.DisposeWithoutAwaitingTessagesInFlightAsync();

      await using var successor = CurrentTestsEndpointHost.Create(root);
      var next = new Receiver();
      successor.RegisterEndpoint(next);
      await successor.StartAsync();
      await next.BothHandled.Task.WaitAsync(TestTimeout);
      next.Handled.Must().SequenceEqual([first.Id, second.Id]);

   }

   static async Task AdmitAsync(ExactlyOnceEndpoint endpoint, ITessagingSqlLayer.IInboxSqlLayer sql,
                                PersistentlyFailingTommand tommand, EndpointId sender, long sequence)
   {
      var body = endpoint.ServiceLocator.Resolve<TessagingSerializer>().SerializeTessage(tommand);
      var type = endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType());
      var position = new DeliveryStreamPosition(sender, sequence, sequence - 1);
      var batch = new InboxBatch([(tommand.Id, type, body, position)]);
      (await sql.AdmitAsync(batch)).NewTessages.Must().Be(1);
   }

   sealed class BlockingMessageException(TaskCompletionSource reading, ManualResetEventSlim release) : Exception
   {
      readonly TaskCompletionSource _reading = reading;
      readonly ManualResetEventSlim _release = release;

      public override string Message
      {
         get
         {
            _reading.TrySetResult();
            if(!_release.Wait(TestTimeout)) throw new TimeoutException("Timed out reading the failed handling attempt.");
            return "Failed before the stop.";
         }
      }
   }

   static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

   sealed class Receiver : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => "StopRacingInboxFailure";
      public static EndpointId Id { get; } = new(Guid.Parse("3530c788-f5fb-4bdb-906b-a89d1bf18f9e"));
      internal Exception? Failure { get; set; }
      internal TaskCompletionSource<CancellationToken> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Release { get; } = NewSignal();
      internal TaskCompletionSource Recorded { get; } = NewSignal();
      internal ConcurrentQueue<TessageId> Handled { get; } = new();
      internal TaskCompletionSource BothHandled { get; } = NewSignal();
      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand(async (PersistentlyFailingTommand tommand, IUnitOfWorkResolver work, CancellationToken token) =>
         {
            if(Failure is {} failure)
            {
               Entered.TrySetResult(token);
               await Release.Task.WaitAsync(TestTimeout, CancellationToken.None);
               throw failure;
            }
            work.OnCommittedSuccessfully(() =>
            {
               Handled.Enqueue(tommand.Id);
               if(Handled.Count == 2) BothHandled.TrySetResult();
            });
         });
      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) =>
         observe.ForTevent((ITessageHandlingAttemptFailed _, IScopeResolver _) => { Recorded.TrySetResult(); return Task.CompletedTask; });
   }
}
