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

namespace Compze.Tessaging.InternalSpecifications;

public partial class When_forced_stop_races_an_inbox_failure
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   [PCT] public Task a_stop_before_the_failed_try_write_preserves_the_previous_history_and_recovery_order() => RunAsync(stopBeforeRecording: true);
   [PCT] public Task a_stop_before_the_terminal_marks_turn_keeps_the_failed_try_and_recovery_order() => RunAsync(stopBeforeRecording: false);

   [PCT] public async Task a_handling_commit_whose_acknowledgement_was_lost_cannot_acquire_a_failed_try_or_terminal_mark()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var endpoint = host.RegisterEndpoint(new Receiver());
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await sql.InitAsync();
      var tommand = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      await AdmitAsync(endpoint, sql, tommand, new EndpointId(Guid.NewGuid()), 1);
      (await sql.MarkAsSucceededAsync(tommand.Id, CancellationToken.None)).Must().Be(1);

      (await sql.RecordFailedTryAsync(tommand.Id, "", "Commit acknowledgement lost", nameof(IOException), TimeSpan.Zero, CancellationToken.None)).Must().Be(0);
      (await sql.MarkAsFailedAsync(tommand.Id, endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType()), null, DateTime.UtcNow, CancellationToken.None)).Must().Be(0);
      (await endpoint.ServiceLocator.Resolve<Inbox.ITessageStorage>().ReadFailureStateAsync(tommand.Id)).Must().Be((0, (DateTime?)null));
      (await sql.GetUnHandledTessagesAsync()).Must().BeEmpty();
   }

   [PCT] public async Task resolving_an_uncertain_failure_write_reads_its_committed_or_rolled_back_state()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var endpoint = host.RegisterEndpoint(new Receiver());
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      var storage = endpoint.ServiceLocator.Resolve<Inbox.ITessageStorage>();
      await sql.InitAsync();
      var tommand = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      await AdmitAsync(endpoint, sql, tommand, new EndpointId(Guid.NewGuid()), 1);
      var mark = new DateTime(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);
      await DecideAsync(commit: false);
      await DecideAsync(commit: true);

      async Task DecideAsync(bool commit)
      {
         var written = NewSignal();
         var decide = NewSignal();
         var writer = Task.Run(async () =>
         {
            using var transaction = new TransactionScope(TransactionScopeOption.RequiresNew,
               new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted }, TransactionScopeAsyncFlowOption.Enabled);
            (await sql.RecordFailedTryAsync(tommand.Id, "", "Failed try", nameof(InvalidOperationException), TimeSpan.Zero, CancellationToken.None)).Must().Be(1);
            (await sql.MarkAsFailedAsync(tommand.Id, endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType()), null, mark, CancellationToken.None)).Must().Be(1);
            written.SetResult();
            await decide.Task.WaitAsync(Patience);
            if(commit) transaction.Complete();
         });
         await written.Task.WaitAsync(Patience);
         var reading = NewSignal();
         var read = Task.Run(() =>
         {
            reading.SetResult();
            return storage.ReadFailureStateAsync(tommand.Id);
         });
         try
         {
            await reading.Task.WaitAsync(Patience);
            (await read.CompletesWithinAsync(TimeSpan.FromMilliseconds(100))).Must().BeFalse();
         }
         finally { decide.TrySetResult(); }
         await writer.WaitAsync(Patience);
         var state = await read.WaitAsync(Patience);
         state.FailedTries.Must().Be(commit ? 1 : 0);
         DateTime? expectedMark = commit ? mark : null;
         state.MarkedFailedUtc.Must().Be(expectedMark);
      }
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
      var first = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      var second = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      //Two admitted rows from the same sender. The recovery scan must keep the second behind the first.
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await sql.InitAsync();
      var sender = new EndpointId(Guid.NewGuid());
      await AdmitAsync(endpoint, sql, first, sender, 1);
      await AdmitAsync(endpoint, sql, second, sender, 2);
      receiver.Failure = stopBeforeRecording ? new FailureWhoseMessageWaits(readingException, readException) : new InvalidOperationException("Failed try");
      await host.StartAsync();
      var token = await receiver.Entered.Task.WaitAsync(Patience);
      var stoppedHandling = NewSignal();
      using var observeStop = token.Register(() => stoppedHandling.TrySetResult());
      var endRetry = NewSignal();
      Task retry = Task.CompletedTask;
      try
      {
         if(!stopBeforeRecording)
         {
            //An administrative retry owns the turn. Use the real engine here to keep it throughout the
            //failed try, without depending on which database or observer thread gets scheduled first.
            var enteredRetry = NewSignal();
            retry = endpoint.ServiceLocator.Resolve<Inbox.HandlerExecutionEngine>().RetryInTurnAsync(TessageId.New(), _ =>
            {
               enteredRetry.SetResult();
               return endRetry.Task;
            });
            await enteredRetry.Task.WaitAsync(Patience);
         }
         receiver.Release.TrySetResult();
         await (stopBeforeRecording ? readingException.Task : receiver.Recorded.Task).WaitAsync(Patience);
         var stopping = endpoint.StopAsync(new CancellationToken(canceled: true));
         await stoppedHandling.Task.WaitAsync(Patience);
         readException.Set();
         endRetry.TrySetResult();
         await stopping.WaitAsync(Patience);
      }
      finally
      {
         receiver.Release.TrySetResult();
         readException.Set();
         endRetry.TrySetResult();
         await retry.WaitAsync(Patience);
      }

      var rows = await sql.GetUnHandledTessagesAsync();
      rows.Select(row => row.TessageId).Must().SequenceEqual([first.Id, second.Id]);
      rows[0].FailedTries.Must().Be(stopBeforeRecording ? 0 : 1);
      (await endpoint.ServiceLocator.Resolve<Inbox.ITessageStorage>().ReadFailureStateAsync(first.Id)).Must().Be((rows[0].FailedTries, (DateTime?)null));
      (await sql.GetFailedTessagesAsync(FailedTessagesQuery.Page(FailedTessagesCursor.First, 10), CancellationToken.None)).Must().BeEmpty();
      await host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();

      await using var successor = CurrentTestsEndpointHost.Create(root);
      var next = new Receiver();
      successor.RegisterEndpoint(next);
      await successor.StartAsync();
      await next.BothHandled.Task.WaitAsync(Patience);
      next.Handled.Must().SequenceEqual([first.Id, second.Id]);

   }

   static async Task AdmitAsync(ExactlyOnceEndpoint endpoint, ITessagingSqlLayer.IInboxSqlLayer sql,
                                MyExactlyOnceTommandWhoseHandlerKeepsFailing tommand, EndpointId sender, long sequence)
   {
      var body = endpoint.ServiceLocator.Resolve<ITessagingSerializer>().SerializeTessage(tommand);
      var type = endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType());
      (await sql.SaveTessageAsync(tommand.Id, type, body, new DeliveryStreamPosition(sender, sequence, sequence - 1)))
         .Must().Be(ITessagingSqlLayer.SaveTessageResult.NewTessage);
   }

   sealed class FailureWhoseMessageWaits(TaskCompletionSource reading, ManualResetEventSlim release) : Exception
   {
      public override string Message
      {
         get
         {
            reading.TrySetResult();
            if(!release.Wait(Patience)) throw new TimeoutException("Timed out reading the failed try.");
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
      protected override RetryPolicy? RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand(async (MyExactlyOnceTommandWhoseHandlerKeepsFailing tommand, IUnitOfWorkResolver work, CancellationToken token) =>
         {
            if(Failure is {} failure)
            {
               Entered.TrySetResult(token);
               await Release.Task.WaitAsync(Patience, CancellationToken.None);
               throw failure;
            }
            work.OnCommittedSuccessfully(() =>
            {
               Handled.Enqueue(tommand.Id);
               if(Handled.Count == 2) BothHandled.TrySetResult();
            });
         });
      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) =>
         observe.ForTevent((ITessageTryFailed _, IScopeResolver _) => { Recorded.TrySetResult(); return Task.CompletedTask; });
   }
}
