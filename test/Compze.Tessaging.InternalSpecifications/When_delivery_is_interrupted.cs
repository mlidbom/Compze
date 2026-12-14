using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.InternalSpecifications;

public partial class When_delivery_is_interrupted
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);
   static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
   enum At { BeforeReceipt, AfterReceipt, BeforeSenderMark, AfterSenderMark }

   [PCT] public Task before_receipt_recovery_sends_the_head_then_its_successor() => InterruptAsync(At.BeforeReceipt);
   [PCT] public Task after_receipt_a_lost_reply_redelivers_the_head_without_running_it_twice() => InterruptAsync(At.AfterReceipt);
   [PCT] public Task after_acknowledgement_stop_joins_the_sender_mark_before_handover() => InterruptAsync(At.BeforeSenderMark);
   [PCT] public Task after_the_sender_mark_recovery_starts_at_the_next_sequence() => InterruptAsync(At.AfterSenderMark);

   static async Task InterruptAsync(At boundary)
   {
      await using var sendersHost = CurrentTestsEndpointHost.Create();
      await using var receiversHost = CurrentTestsEndpointHost.Create();
      var sender = sendersHost.RegisterEndpoint(new Sender());
      var receiver = new Receiver();
      var target = receiversHost.RegisterEndpoint(receiver);
      await sendersHost.StartAsync();
      await receiversHost.StartAsync();
      var storage = sender.ServiceLocator.Resolve<Outbox.ITessageStorage>();
      var head = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      var tail = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      foreach(var tommand in new[] { head, tail })
         TransactionScopeCe.Execute(() => storage.SaveTessage(storage.TheWireRepresentationOf(tommand, tommand.Id), [Receiver.Id]));

      var reached = Signal();
      var finishMark = Signal();
      var tailRecorded = Signal();
      var attempts = new ConcurrentQueue<TessageId>();
      var poster = sender.ServiceLocator.Resolve<ITransportMessagePoster>();
      var discovery = sender.ServiceLocator.Resolve<IEndpointInformationQueryTransport>();
      var firstPoster = new Posting(async (outgoing, address, predecessor, token) =>
      {
         attempts.Enqueue(outgoing.TessageId);
         if(boundary == At.BeforeReceipt) await InterruptReplyAsync(token);
         await poster.PostAsync(outgoing, address, predecessor, token);
         if(boundary == At.AfterReceipt) await InterruptReplyAsync(token);
      });
      var firstStorage = new MarkingReceipt(storage, async (id, peer) =>
      {
         if(boundary == At.BeforeSenderMark) await HoldMarkAsync();
         await storage.MarkAsReceivedAsync(id, peer);
         if(boundary == At.AfterSenderMark) await HoldMarkAsync();
      });
      using var queues = new BestEffortTeventQueues([], [], sender.ServiceLocator.Resolve<ITypeMap>(), new NullOpTessagesInFlightTracker());
      await using(var first = NewConnection(sender, target.Address!, firstPoster, discovery, queues, firstStorage))
      {
         await first.InitAsync(CancellationToken.None);
         first.StartDelivery();
         try
         {
            await reached.Task.WaitAsync(Patience);
            first.BeginStoppingDelivery();
            var joined = first.AwaitDeliveryStoppedAsync();
            if(boundary is At.BeforeSenderMark or At.AfterSenderMark) joined.IsCompleted.Must().BeFalse();
            var owed = await storage.GetUndeliveredTessagesForEndpointAsync(Receiver.Id, CancellationToken.None);
            owed.Select(row => row.TessageId).Must().SequenceEqual(boundary == At.AfterSenderMark ? [tail.Id] : [head.Id, tail.Id]);
            finishMark.TrySetResult();
            await joined.WaitAsync(Patience);
         }
         finally { finishMark.TrySetResult(); }
      }
      attempts.Must().SequenceEqual([head.Id]);
      var replay = new Posting(async (outgoing, address, predecessor, token) =>
      {
         attempts.Enqueue(outgoing.TessageId);
         await poster.PostAsync(outgoing, address, predecessor, token);
      });
      var recoveredStorage = new MarkingReceipt(storage, async (id, peer) =>
      {
         await storage.MarkAsReceivedAsync(id, peer);
         if(id == tail.Id) tailRecorded.SetResult();
      });
      await using var next = NewConnection(sender, target.Address!, replay, discovery, queues, recoveredStorage);
      await next.InitAsync(CancellationToken.None);
      next.StartDelivery();
      await tailRecorded.Task.WaitAsync(Patience);
      await receiver.TwoTommands.Task.WaitAsync(Patience);
      receiver.Commits.Must().SequenceEqual([head.Id, tail.Id]);
      attempts.Must().SequenceEqual(boundary is At.BeforeReceipt or At.AfterReceipt ? [head.Id, head.Id, tail.Id] : [head.Id, tail.Id]);
      (await storage.GetUndeliveredTessagesForEndpointAsync(Receiver.Id, CancellationToken.None)).Must().BeEmpty();

      async Task InterruptReplyAsync(CancellationToken token)
      {
         reached.SetResult();
         await Task.Delay(Timeout.InfiniteTimeSpan, token);
      }
      async Task HoldMarkAsync()
      {
         reached.SetResult();
         await finishMark.Task.WaitAsync(Patience);
      }
   }

   static TessagingConnection NewConnection(ExactlyOnceEndpoint sender, EndpointAddress address, ITransportMessagePoster poster,
                                             IEndpointInformationQueryTransport discovery, BestEffortTeventQueues queues,
                                             Outbox.ITessageStorage? storage = null, ITessagesInFlightTracker? tracker = null) =>
      new(tracker ?? new NullOpTessagesInFlightTracker(), address, sender.ServiceLocator.Resolve<ITessagingSerializer>(), poster, discovery,
          new TessagingConnection.BestEffortDeliveryStream.Factory(queues, sender.ServiceLocator.Resolve<BestEffortAttachments>()),
          storage == null ? null : new TessagingConnection.ExactlyOnceDeliveryStream.Factory(storage, sender.ServiceLocator.Resolve<Outbox.Numbering>(), mostTessagesInABatch: 1), sender.ServiceLocator.Resolve<ITaskRunner>());

   sealed class Posting(Func<TransportTessage.OutGoing, EndpointAddress, long?, CancellationToken, Task> post) : ITransportMessagePoster
   {
      public Task PostAsync(TransportTessage.OutGoing tessage, EndpointAddress endPointAddress, long? deliveryStreamPredecessorSequenceNumber = null, CancellationToken cancellationToken = default) =>
         post(tessage, endPointAddress, deliveryStreamPredecessorSequenceNumber, cancellationToken);

      public async Task PostAsync(IReadOnlyList<(TransportTessage.OutGoing Tessage, long PredecessorSequenceNumber)> tessages, EndpointAddress endPointAddress, CancellationToken cancellationToken)
      {
         foreach(var (tessage, predecessor) in tessages) await post(tessage, endPointAddress, predecessor, cancellationToken);
      }
   }

   sealed class MarkingReceipt(Outbox.ITessageStorage inner, Func<TessageId, EndpointId, Task> mark) : Outbox.ITessageStorage
   {
      public Task MarkAsReceivedAsync(TessageId id, EndpointId peer) => mark(id, peer);

      public async Task MarkAsReceivedAsync(IReadOnlyList<TessageId> ids, EndpointId peer)
      {
         foreach(var id in ids) await mark(id, peer);
      }
      public Task RecordTheStrandedTessageAtAsReceivedAsync(EndpointId peer, long sequence, CancellationToken cancellationToken) => inner.RecordTheStrandedTessageAtAsReceivedAsync(peer, sequence, cancellationToken);
      public Task StartAsync() => inner.StartAsync();
      public TransportTessage.OutGoing TheWireRepresentationOf(ITessage tessage, TessageId id) => inner.TheWireRepresentationOf(tessage, id);
      public IReadOnlyDictionary<EndpointId, long> SaveTessage(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> peers) => inner.SaveTessage(tessage, peers);
      public Task<IReadOnlyDictionary<EndpointId, long>> SaveTessageAsync(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> peers) => inner.SaveTessageAsync(tessage, peers);
      public Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId peer, long sequence, CancellationToken cancellationToken) => inner.GetDeliveryStreamPredecessorSequenceNumberAsync(peer, sequence, cancellationToken);
      public Task RecordDeliveryFailureAsync(TessageId id, EndpointId peer, Exception? failure, CancellationToken cancellationToken) => inner.RecordDeliveryFailureAsync(id, peer, failure, cancellationToken);
      public Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId peer, CancellationToken cancellationToken) => inner.GetUndeliveredTessagesForEndpointAsync(peer, cancellationToken);
      public Task StrandUndeliveredTessagesAsync(EndpointId peer, IReadOnlyList<TessageId> ids, CancellationToken cancellationToken) => inner.StrandUndeliveredTessagesAsync(peer, ids, cancellationToken);
      public Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>> NumberTheCommittedAsync(int most, CancellationToken cancellationToken) => inner.NumberTheCommittedAsync(most, cancellationToken);
      public Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> TryNumberInTheUnitOfWorkAsync(int most, CancellationToken cancellationToken) => inner.TryNumberInTheUnitOfWorkAsync(most, cancellationToken);
      public Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> SaveAndTryToNumberAsync(IReadOnlyList<(TransportTessage.OutGoing Tessage, IReadOnlyList<EndpointId> Receivers)> tessages, int most) => inner.SaveAndTryToNumberAsync(tessages, most);
   }

   sealed class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "InterruptedSender";
      public static EndpointId Id { get; } = new(Guid.Parse("592b746f-3554-4356-8442-f1e98aa5bba0"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }

   sealed class Receiver : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => "InterruptedReceiver";
      public static EndpointId Id { get; } = new(Guid.Parse("d1893248-84cf-4444-856f-e709bcc0741c"));
      internal ConcurrentQueue<TessageId> Commits { get; } = new();
      internal ConcurrentQueue<int> Tevents { get; } = new();
      internal TaskCompletionSource TwoTommands { get; } = Signal();
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((MyExactlyOnceTommandWhoseHandlerKeepsFailing tommand, IUnitOfWorkResolver work) =>
         {
            work.OnCommittedSuccessfully(() =>
            {
               Commits.Enqueue(tommand.Id);
               if(Commits.Count == 2) TwoTommands.TrySetResult();
            });
            return Task.CompletedTask;
         });
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent((INumberTevent.Published tevent) => Tevents.Enqueue(tevent.SequenceNumber));
   }
}
