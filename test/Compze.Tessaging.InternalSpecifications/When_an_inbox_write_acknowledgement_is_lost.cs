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
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.InternalSpecifications;

public class When_an_inbox_write_acknowledgement_is_lost
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   [PCT] public Task a_committed_handling_with_a_failed_scope_disposal_releases_the_next_row_without_a_read_or_reclaim() =>
      ExerciseAsync(loseHandlingAcknowledgement: true);

   [PCT] public Task lost_failed_try_and_mark_acknowledgements_are_settled_before_an_administrative_retry_can_take_the_row() =>
      ExerciseAsync(loseHandlingAcknowledgement: false);

   static async Task ExerciseAsync(bool loseHandlingAcknowledgement)
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var head = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      var tail = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      var declaration = new Receiver(head.Id, loseHandlingAcknowledgement);
      var resolver = host.RegisterEndpoint(declaration).ServiceLocator;
      var storage = new StorageWithAcknowledgements(resolver.Resolve<Inbox.ITessageStorage>(), acknowledgeFailureWrites: loseHandlingAcknowledgement);
      var runner = resolver.Resolve<ITaskRunner>();
      var administration = resolver.Resolve<AdministrationTeventDispatcher>();
      var map = resolver.Resolve<ITypeMap>();
      var serializer = resolver.Resolve<ITessagingSerializer>();
      await using var engine = new Inbox.HandlerExecutionEngine(new NullOpTessagesInFlightTracker(), resolver.Resolve<TessageHandlerExecutor>(),
         resolver.Resolve<TessageHandlerRoster>(), resolver.Resolve<IScopeFactory>(), storage, runner,
         RetryPolicy.GiveUpAfter(TimeSpan.Zero), administration, Receiver.Id);
      await using var inbox = new Inbox(engine, storage, resolver.Resolve<TeventObservationDispatcher>(), administration, runner, map, serializer, resolver.Resolve<FatalFailures>(), resolver.Resolve<EndpointConfiguration>());
      await inbox.StartAsync();
      //The startup walk republishes any mark its query sees. Count the live marking turn only after
      //that real query has read the empty inbox, before either tessage can be admitted.
      (await storage.StartupPageSize.Task.WaitAsync(Patience)).Must().Be(0);
      var sender = new EndpointId(Guid.NewGuid());
      await ReceiveAsync(head, 1);
      await ReceiveAsync(tail, 2);

      if(!loseHandlingAcknowledgement)
      {
         try
         {
            var markedAt = await storage.MarkCommitted.Task.WaitAsync(Patience);
            var durable = (await inbox.GetFailedTessagesAsync(FailedTessagesQuery.Page(FailedTessagesCursor.First, 10))).Single();
            durable.TessageId.Must().Be(head.Id);
            durable.FailedTries.Must().Be(1);
            durable.MarkedFailedUtc.Must().Be(markedAt);
            var retry = inbox.RetryAsync(head.Id);
            retry.IsCompleted.Must().BeFalse();
            storage.ReturnLostMarkAcknowledgement.TrySetResult();
            await retry.WaitAsync(Patience);
         }
         finally { storage.ReturnLostMarkAcknowledgement.TrySetResult(); }
      }
      await declaration.TwoCommits.Task.WaitAsync(Patience);
      await inbox.DrainAndStopHandlingAsync(CancellationToken.None);
      await administration.StopAsync();

      if(loseHandlingAcknowledgement)
      {
         declaration.Commits.Must().SequenceEqual([head.Id, tail.Id]);
         storage.Claims.Must().SequenceEqual([head.Id, tail.Id]);
         storage.FailedTryResults.Must().SequenceEqual([false]);
         storage.LockingReads.Must().Be(0);
         declaration.Marks.Must().BeEmpty();
      }
      else
      {
         declaration.Commits.Must().SequenceEqual([tail.Id, head.Id]);
         storage.Claims.Must().SequenceEqual([head.Id, tail.Id, head.Id]);
         storage.FailedTryResults.Must().SequenceEqual([true]);
         storage.LockingReads.Must().Be(2);
         declaration.Marks.Must().SequenceEqual([head.Id]);
      }
      (await storage.GetFailedTessagesAsync(FailedTessagesQuery.Page(FailedTessagesCursor.First, 10), CancellationToken.None)).Must().BeEmpty();
      (await storage.GetUnHandledTessagesAsync()).Must().BeEmpty();

      Task ReceiveAsync(MyExactlyOnceTommandWhoseHandlerKeepsFailing tommand, long sequence) =>
         inbox.ReceiveAsync(new TransportTessage.InComing(serializer.SerializeTessage(tommand), map.GetId(tommand.GetType()).CanonicalString,
            tommand.Id, map, serializer, new DeliveryStreamPosition(sender, sequence, sequence - 1)));
   }

   sealed class Receiver(TessageId head, bool loseHandlingAcknowledgement) : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => "LostInboxReply";
      public static EndpointId Id { get; } = new(Guid.Parse("2ba3a555-240e-4e31-bf76-26e5d69324bf"));
      int _headAttempts;
      internal ConcurrentQueue<TessageId> Commits { get; } = new();
      internal ConcurrentQueue<TessageId> Marks { get; } = new();
      internal TaskCompletionSource TwoCommits { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      protected override void RegisterComponents(IComponentRegistrar registrar) =>
         registrar.RequireTessagingInternalSpecificationTypeMappings().Register(Scoped.For<FailAfterCommit>().CreatedBy(() => new FailAfterCommit()));

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((MyExactlyOnceTommandWhoseHandlerKeepsFailing tommand, IUnitOfWorkResolver work) =>
         {
            if(tommand.Id == head && Interlocked.Increment(ref _headAttempts) == 1)
            {
               if(!loseHandlingAcknowledgement) throw new InvalidOperationException("The first try failed.");
               work.Resolve<FailAfterCommit>();
            }
            work.OnCommittedSuccessfully(() =>
            {
               Commits.Enqueue(tommand.Id);
               if(Commits.Count == 2) TwoCommits.TrySetResult();
            });
            return Task.CompletedTask;
         });
      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) =>
         observe.ForTevent((ITessageMarkedFailed mark, IScopeResolver _) => { Marks.Enqueue(mark.TessageId); return Task.CompletedTask; });
   }

   sealed class FailAfterCommit : IDisposable
   {
      public void Dispose() => throw new IOException("The handling scope ended after its transaction committed.");
   }

   //The real store performs every write and locking read. Only delivery of the two successful write
   //acknowledgements to the engine is interrupted, at boundaries that a transport timing test cannot locate.
   sealed class StorageWithAcknowledgements(Inbox.ITessageStorage inner, bool acknowledgeFailureWrites) : Inbox.ITessageStorage
   {
      internal ConcurrentQueue<TessageId> Claims { get; } = new();
      internal ConcurrentQueue<bool> FailedTryResults { get; } = new();
      internal int LockingReads;
      internal TaskCompletionSource<int> StartupPageSize { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource<DateTime> MarkCommitted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource ReturnLostMarkAcknowledgement { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      public Task<bool> TryClaimForHandlingAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken)
      {
         Claims.Enqueue(tessage.TessageId);
         return inner.TryClaimForHandlingAsync(tessage, cancellationToken);
      }
      public async Task<bool> TryRecordFailedTryAsync(TransportTessage.InComing tessage, HandlingFailure failure, TimeSpan failingTime, CancellationToken cancellationToken)
      {
         var recorded = await inner.TryRecordFailedTryAsync(tessage, failure, failingTime, cancellationToken);
         FailedTryResults.Enqueue(recorded);
         if(!acknowledgeFailureWrites) throw new IOException("Failed-try acknowledgement lost.");
         return recorded;
      }
      public async Task<DateTime> MarkAsFailedAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken)
      {
         var markedAt = await inner.MarkAsFailedAsync(tessage, cancellationToken);
         if(acknowledgeFailureWrites) return markedAt;
         MarkCommitted.SetResult(markedAt);
         await ReturnLostMarkAcknowledgement.Task.WaitAsync(Patience, CancellationToken.None);
         throw new IOException("Terminal-mark acknowledgement lost.");
      }
      public Task<(int FailedTries, DateTime? MarkedFailedUtc)> ReadFailureStateAsync(TessageId id)
      {
         Interlocked.Increment(ref LockingReads);
         return inner.ReadFailureStateAsync(id);
      }
      public Task StartAsync() => inner.StartAsync();
      public Task<ITessagingSqlLayer.SaveTessageResult> SaveIncomingTessageAsync(TransportTessage.InComing tessage) => inner.SaveIncomingTessageAsync(tessage);
      public Task SaveTessageSentToItselfAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken) => inner.SaveTessageSentToItselfAsync(tessage, cancellationToken);
      public Task MarkAsSucceededAsync(TransportTessage.InComing tessage, CancellationToken cancellationToken) => inner.MarkAsSucceededAsync(tessage, cancellationToken);
      public Task<IReadOnlyList<ITessagingSqlLayer.UnHandledTessage>> GetUnHandledTessagesAsync() => inner.GetUnHandledTessagesAsync();
      public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken)
      {
         var page = await inner.GetFailedTessagesAsync(query, cancellationToken);
         StartupPageSize.TrySetResult(page.Count);
         return page;
      }
      public Task<ITessagingSqlLayer.UnHandledTessage?> TryMarkForRetryAsync(TessageId id, CancellationToken cancellationToken) => inner.TryMarkForRetryAsync(id, cancellationToken);
   }
}
