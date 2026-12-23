using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private.Tevents;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

namespace Compze.Tessaging.InternalSpecifications;

public class When_an_inbox_write_acknowledgement_is_lost
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

   [PCT] public Task a_committed_handling_with_a_failed_scope_disposal_releases_the_next_row_without_reclaiming_it() =>
      ExerciseAsync(LostAcknowledgement.Handling);

   [PCT] public Task a_failed_handling_attempt_whose_acknowledgement_is_lost_stops_dispatch_with_its_recorded_history_intact() =>
      ExerciseAsync(LostAcknowledgement.FailedHandlingAttempt);

   [PCT] public Task a_failed_mark_whose_acknowledgement_is_lost_stops_dispatch_with_the_row_marked_failed() =>
      ExerciseAsync(LostAcknowledgement.FailedMark);

   enum LostAcknowledgement { Handling, FailedHandlingAttempt, FailedMark }

   static async Task ExerciseAsync(LostAcknowledgement lost)
   {
      await using var host = MatrixEndpointHost.Create();
      var head = new PersistentlyFailingTommand();
      var tail = new PersistentlyFailingTommand();
      var declaration = new Receiver(head.Id, lost == LostAcknowledgement.Handling);
      var endpoint = host.RegisterEndpoint(declaration);
      var resolver = endpoint.ServiceLocator;
      var storage = new StorageWithAcknowledgements(resolver.Resolve<Inbox.ITessageStorage>(), lost);
      var runner = resolver.Resolve<ITaskRunner>();
      var administration = resolver.Resolve<AdministrationTeventDispatcher>();
      var map = resolver.Resolve<ITypeMap>();
      var serializer = resolver.Resolve<TessagingSerializer>();
      await using var engine = new Inbox.HandlerExecutionEngine(new NullOpTessagesInFlightTracker(), resolver.Resolve<TessageHandlerExecutor>(),
         resolver.Resolve<TessageHandlerMap>(), resolver.Resolve<OrderingPartitioner>(), resolver.Resolve<IScopeFactory>(), storage, runner,
         RetryPolicy.GiveUpAfter(TimeSpan.Zero), administration, Receiver.Id, resolver.Resolve<InboxClock>());
      await using var inbox = new Inbox(engine, storage, resolver.Resolve<TeventObservationDispatcher>(), administration, runner, map, serializer, resolver.Resolve<FatalFailures>(), resolver.Resolve<EndpointConfiguration>());
      await inbox.OpenAsync(CancellationToken.None);
      inbox.Recover(await inbox.GetUnhandledTessagesAsync(CancellationToken.None));
      inbox.StartHandling();
      var sender = new EndpointId(Guid.NewGuid());
      await ReceiveAsync(head, 1);
      await ReceiveAsync(tail, 2);

      if(lost == LostAcknowledgement.FailedMark)
      {
         //An administrative retry finds the mark durable while the marking turn still owns the head.
         //After the write loses its acknowledgement, the mark stays in place for restart.
         await storage.MarkCommitted.Task.WaitAsync(TestTimeout);
         var retry = inbox.RetryAsync(head.Id, CancellationToken.None);
         try { retry.IsCompleted.Must().BeFalse(); }
         finally { storage.LoseMarkAcknowledgement.TrySetResult(); }
         try { await retry.WaitAsync(TestTimeout); }
         catch(OperationCanceledException) when(retry.IsCanceled) {} //The fatal stop cancelled the pending retry.
      }

      if(lost == LostAcknowledgement.Handling)
      {
         await declaration.TwoCommits.Task.WaitAsync(TestTimeout);
         declaration.Commits.Must().SequenceEqual([head.Id, tail.Id]);
         storage.Claims.Must().SequenceEqual([head.Id, tail.Id]);
         storage.FailedHandlingAttemptResults.Must().SequenceEqual([false]);
         (await storage.GetUnhandledTessagesAsync(CancellationToken.None)).Must().BeEmpty();
      }
      else
      {
         var fatal = resolver.Resolve<FatalFailures>();
         await fatal.FirstReported.WaitAsync(TestTimeout);
         await inbox.DrainAndStopHandlingAsync(new CancellationToken(canceled: true));
         fatal.Reported.Single().InnerException!.Message.Must().Contain("acknowledgement lost");
         storage.Claims.Must().SequenceEqual([head.Id]);
         declaration.Commits.Must().BeEmpty();
         var backlog = await storage.GetUnhandledTessagesAsync(CancellationToken.None);
         var marked = await inbox.GetFailedTessagesAsync(FailedTessagesQuery.Page(FailedTessagesCursor.First, 10), CancellationToken.None);
         if(lost == LostAcknowledgement.FailedHandlingAttempt)
         {
            backlog.Select(it => it.TessageId).Must().SequenceEqual([head.Id, tail.Id]);
            backlog[0].FailedHandlingAttempts.Must().Be(1);
            marked.Must().BeEmpty();
         }
         else
         {
            backlog.Select(it => it.TessageId).Must().SequenceEqual([tail.Id]);
            marked.Single().TessageId.Must().Be(head.Id);
            marked.Single().FailedHandlingAttempts.Must().Be(1);
         }
      }
      await administration.StopAsync();
      if(lost != LostAcknowledgement.Handling)
      {
         var stopped = await host.AwaitFatalStopAsync(endpoint, TestTimeout); //Awaited, so disposing the host doesn't throw it.
         stopped.Flatten().InnerExceptions.Single().InnerException!.Message.Must().Contain("acknowledgement lost");
      }

      Task ReceiveAsync(PersistentlyFailingTommand tommand, long sequence) =>
         inbox.ReceiveAsync([new TransportTessage.Incoming(serializer.SerializeTessage(tommand), map.GetId(tommand.GetType()).CanonicalString,
            tommand.Id, map, serializer, new DeliveryStreamPosition(sender, sequence, sequence - 1))]);
   }

   sealed class Receiver(TessageId head, bool loseHandlingAcknowledgement) : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => "LostInboxReply";
      public static EndpointId Id { get; } = new(Guid.Parse("2ba3a555-240e-4e31-bf76-26e5d69324bf"));
      readonly TessageId _head = head;
      readonly bool _loseHandlingAcknowledgement = loseHandlingAcknowledgement;
      int _headAttempts;
      internal ConcurrentQueue<TessageId> Commits { get; } = new();
      internal TaskCompletionSource TwoCommits { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      protected override void RegisterComponents(IComponentRegistrar registrar) =>
         registrar.RequireTessagingInternalSpecificationTypeMappings().Register(Scoped.For<FailAfterCommit>().CreatedBy(() => new FailAfterCommit()));

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((PersistentlyFailingTommand tommand, IUnitOfWorkResolver work) =>
         {
            if(tommand.Id == _head && Interlocked.Increment(ref _headAttempts) == 1)
            {
               if(!_loseHandlingAcknowledgement) throw new InvalidOperationException("The first handling attempt failed.");
               work.Resolve<FailAfterCommit>();
            }
            work.OnCommittedSuccessfully(() =>
            {
               Commits.Enqueue(tommand.Id);
               if(Commits.Count == 2) TwoCommits.TrySetResult();
            });
            return Task.CompletedTask;
         });
   }

   sealed class FailAfterCommit : IDisposable
   {
      public void Dispose() => throw new IOException("The handling scope ended after its transaction committed.");
   }

   //The real store performs every write and recovery scan. Only delivery of the two successful write
   //acknowledgements to the engine is interrupted, at boundaries that a transport timing test cannot locate.
   sealed class StorageWithAcknowledgements(Inbox.ITessageStorage inner, LostAcknowledgement lost) : Inbox.ITessageStorage
   {
      readonly Inbox.ITessageStorage _inner = inner;
      readonly LostAcknowledgement _lost = lost;
      internal TaskCompletionSource MarkCommitted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource LoseMarkAcknowledgement { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal ConcurrentQueue<TessageId> Claims { get; } = new();
      internal ConcurrentQueue<bool> FailedHandlingAttemptResults { get; } = new();
      public Task<bool> TryClaimForHandlingAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken)
      {
         Claims.Enqueue(tessage.TessageId);
         return _inner.TryClaimForHandlingAsync(tessage, cancellationToken);
      }
      public async Task<bool> TryRecordFailedHandlingAttemptAsync(TransportTessage.Incoming tessage, HandlingFailure failure, TimeSpan failingDuration, CancellationToken cancellationToken)
      {
         var recorded = await _inner.TryRecordFailedHandlingAttemptAsync(tessage, failure, failingDuration, cancellationToken);
         FailedHandlingAttemptResults.Enqueue(recorded);
         if(_lost == LostAcknowledgement.FailedHandlingAttempt) throw new IOException("Failed handling attempt acknowledgement lost.");
         return recorded;
      }
      public async Task<DateTime> MarkAsFailedAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken)
      {
         var markedAt = await _inner.MarkAsFailedAsync(tessage, cancellationToken);
         if(_lost != LostAcknowledgement.FailedMark) return markedAt;
         MarkCommitted.SetResult();
         await LoseMarkAcknowledgement.Task.WaitAsync(TestTimeout, CancellationToken.None);
         throw new IOException("Terminal-mark acknowledgement lost.");
      }
      public Task StartAsync() => _inner.StartAsync();
      public Task<InboxBatch.Admission> SaveIncomingTessagesAsync(IReadOnlyList<TransportTessage.Incoming> tessages) => _inner.SaveIncomingTessagesAsync(tessages);
      public void SaveSelfSentTessage(TransportTessage.Incoming tessage) => _inner.SaveSelfSentTessage(tessage);
      public Task SaveSelfSentTessageAsync(TransportTessage.Incoming tessage) => _inner.SaveSelfSentTessageAsync(tessage);
      public Task DeleteHandledAsync(TransportTessage.Incoming tessage, CancellationToken cancellationToken) => _inner.DeleteHandledAsync(tessage, cancellationToken);
      public Task<IReadOnlyList<ITessagingSqlLayer.UnhandledTessage>> GetUnhandledTessagesAsync(CancellationToken cancellationToken) => _inner.GetUnhandledTessagesAsync(cancellationToken);
      public Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken) => _inner.GetFailedTessagesAsync(query, cancellationToken);
      public Task<ITessagingSqlLayer.UnhandledTessage?> TryMarkForRetryAsync(TessageId id, CancellationToken cancellationToken) => _inner.TryMarkForRetryAsync(id, cancellationToken);
   }
}
