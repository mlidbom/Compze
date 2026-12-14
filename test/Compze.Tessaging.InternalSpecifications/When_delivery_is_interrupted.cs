using System.Collections.Concurrent;
using Compze.Contracts;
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

   //The first connection delivers the first and the second tommand in one batch, and is interrupted at the boundary. The third is
   //saved once it has stopped, so the next connection's first batch holds whatever of the three the first left undelivered.
   [PCT] public Task before_receipt_recovery_delivers_the_batch_again_together_with_what_was_saved_since() => InterruptAsync(At.BeforeReceipt);
   [PCT] public Task after_receipt_a_lost_reply_delivers_the_batch_again_together_with_what_was_saved_since_without_running_any_of_it_twice() => InterruptAsync(At.AfterReceipt);
   [PCT] public Task after_acknowledgement_stop_joins_the_senders_mark_of_the_batch_before_handover() => InterruptAsync(At.BeforeSenderMark);
   [PCT] public Task after_the_senders_mark_recovery_starts_after_the_batch() => InterruptAsync(At.AfterSenderMark);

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
      var first = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      var second = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      var third = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      var names = new Dictionary<TessageId, string> { [first.Id] = "first", [second.Id] = "second", [third.Id] = "third" };
      Save(first);
      Save(second);

      var reached = Signal();
      var finishMark = Signal();
      var thirdRecorded = Signal();
      var exchanges = new ConcurrentQueue<string>();
      var poster = sender.ServiceLocator.Resolve<ITransportMessagePoster>();
      var discovery = sender.ServiceLocator.Resolve<IEndpointInformationQueryTransport>();
      var firstPoster = Posting.OfExactlyOnceTessages(async (batch, address, token) =>
      {
         exchanges.Enqueue(Described(batch));
         if(boundary == At.BeforeReceipt) await InterruptReplyAsync(token);
         await poster.PostAsync(batch, address, token);
         if(boundary == At.AfterReceipt) await InterruptReplyAsync(token);
      });
      var firstStorage = new MarkingReceipt(storage, async (ids, peer) =>
      {
         if(boundary == At.BeforeSenderMark) await HoldMarkAsync();
         await storage.MarkAsReceivedAsync(ids, peer);
         if(boundary == At.AfterSenderMark) await HoldMarkAsync();
      });
      using var queues = new BestEffortTeventQueues([], [], sender.ServiceLocator.Resolve<ITypeMap>(), new NullOpTessagesInFlightTracker());
      await using(var firstConnection = NewConnection(sender, target.Address!, firstPoster, discovery, queues, firstStorage))
      {
         await firstConnection.InitAsync(CancellationToken.None);
         firstConnection.StartDelivery();
         try
         {
            await reached.Task.WaitAsync(Patience);
            firstConnection.BeginStoppingDelivery();
            var joined = firstConnection.AwaitDeliveryStoppedAsync();
            if(boundary is At.BeforeSenderMark or At.AfterSenderMark) joined.IsCompleted.Must().BeFalse();
            var owed = await storage.GetUndeliveredTessagesForEndpointAsync(Receiver.Id, CancellationToken.None);
            owed.Select(row => row.TessageId).Must().SequenceEqual(boundary == At.AfterSenderMark ? [] : [first.Id, second.Id]);
            finishMark.TrySetResult();
            await joined.WaitAsync(Patience);
         }
         finally { finishMark.TrySetResult(); }
      }
      exchanges.Must().SequenceEqual(["first second"]);
      Save(third);

      var replay = Posting.OfExactlyOnceTessages(async (batch, address, token) =>
      {
         exchanges.Enqueue(Described(batch));
         await poster.PostAsync(batch, address, token);
      });
      var recoveredStorage = new MarkingReceipt(storage, async (ids, peer) =>
      {
         await storage.MarkAsReceivedAsync(ids, peer);
         if(ids.Contains(third.Id)) thirdRecorded.SetResult();
      });
      await using var next = NewConnection(sender, target.Address!, replay, discovery, queues, recoveredStorage);
      await next.InitAsync(CancellationToken.None);
      next.StartDelivery();
      await thirdRecorded.Task.WaitAsync(Patience);
      await receiver.ThreeTommands.Task.WaitAsync(Patience);
      receiver.Commits.Must().SequenceEqual([first.Id, second.Id, third.Id]);
      exchanges.Must().SequenceEqual(boundary is At.BeforeReceipt or At.AfterReceipt ? ["first second", "first second third"] : ["first second", "third"]);
      (await storage.GetUndeliveredTessagesForEndpointAsync(Receiver.Id, CancellationToken.None)).Must().BeEmpty();

      void Save(MyExactlyOnceTommandWhoseHandlerKeepsFailing tommand) =>
         TransactionScopeCe.Execute(() => storage.SaveTessage(storage.TheWireRepresentationOf(tommand, tommand.Id), [Receiver.Id]));
      string Described(IReadOnlyList<(TransportTessage.OutGoing Tessage, long PredecessorSequenceNumber)> batch) =>
         string.Join(" ", batch.Select(it => names[it.Tessage.TessageId]));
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
          storage == null ? null : new TessagingConnection.ExactlyOnceDeliveryStream.Factory(storage), sender.ServiceLocator.Resolve<ITaskRunner>());

   ///<summary>Posts what the delivery streams post as the specification has it: the best-effort tevents one at a time, or the<br/>
   /// exactly-once tessages a batch at a time.</summary>
   sealed class Posting : ITransportMessagePoster
   {
      readonly Func<TransportTessage.OutGoing, EndpointAddress, long?, CancellationToken, Task>? _postABestEffortTevent;
      readonly Func<IReadOnlyList<(TransportTessage.OutGoing Tessage, long PredecessorSequenceNumber)>, EndpointAddress, CancellationToken, Task>? _postExactlyOnceTessages;

      Posting(Func<TransportTessage.OutGoing, EndpointAddress, long?, CancellationToken, Task>? postABestEffortTevent,
              Func<IReadOnlyList<(TransportTessage.OutGoing Tessage, long PredecessorSequenceNumber)>, EndpointAddress, CancellationToken, Task>? postExactlyOnceTessages)
      {
         _postABestEffortTevent = postABestEffortTevent;
         _postExactlyOnceTessages = postExactlyOnceTessages;
      }

      internal static Posting OfBestEffortTevents(Func<TransportTessage.OutGoing, EndpointAddress, long?, CancellationToken, Task> post) => new(post, null);

      internal static Posting OfExactlyOnceTessages(Func<IReadOnlyList<(TransportTessage.OutGoing Tessage, long PredecessorSequenceNumber)>, EndpointAddress, CancellationToken, Task> post) => new(null, post);

      public Task PostAsync(TransportTessage.OutGoing tessage, EndpointAddress endPointAddress, long? deliveryStreamPredecessorSequenceNumber = null, CancellationToken cancellationToken = default) =>
         _postABestEffortTevent._assert().NotNull()(tessage, endPointAddress, deliveryStreamPredecessorSequenceNumber, cancellationToken);

      public Task PostAsync(IReadOnlyList<(TransportTessage.OutGoing Tessage, long PredecessorSequenceNumber)> tessages, EndpointAddress endPointAddress, CancellationToken cancellationToken) =>
         _postExactlyOnceTessages._assert().NotNull()(tessages, endPointAddress, cancellationToken);
   }

   sealed class MarkingReceipt(Outbox.ITessageStorage inner, Func<IReadOnlyList<TessageId>, EndpointId, Task> mark) : Outbox.ITessageStorage
   {
      public Task MarkAsReceivedAsync(IReadOnlyList<TessageId> ids, EndpointId peer) => mark(ids, peer);
      public Task RecordTheStrandedTessageAtAsReceivedAsync(EndpointId peer, long sequence, CancellationToken cancellationToken) => inner.RecordTheStrandedTessageAtAsReceivedAsync(peer, sequence, cancellationToken);
      public Task StartAsync() => inner.StartAsync();
      public TransportTessage.OutGoing TheWireRepresentationOf(ITessage tessage, TessageId id) => inner.TheWireRepresentationOf(tessage, id);
      public IReadOnlyDictionary<EndpointId, long> SaveTessage(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> peers) => inner.SaveTessage(tessage, peers);
      public Task<IReadOnlyDictionary<EndpointId, long>> SaveTessageAsync(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> peers) => inner.SaveTessageAsync(tessage, peers);
      public Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId peer, long sequence, CancellationToken cancellationToken) => inner.GetDeliveryStreamPredecessorSequenceNumberAsync(peer, sequence, cancellationToken);
      public Task RecordDeliveryFailureAsync(TessageId id, EndpointId peer, Exception? failure, CancellationToken cancellationToken) => inner.RecordDeliveryFailureAsync(id, peer, failure, cancellationToken);
      public Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId peer, CancellationToken cancellationToken) => inner.GetUndeliveredTessagesForEndpointAsync(peer, cancellationToken);
      public Task StrandUndeliveredTessagesAsync(EndpointId peer, IReadOnlyList<TessageId> ids, CancellationToken cancellationToken) => inner.StrandUndeliveredTessagesAsync(peer, ids, cancellationToken);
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
      internal TaskCompletionSource ThreeTommands { get; } = Signal();
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((MyExactlyOnceTommandWhoseHandlerKeepsFailing tommand, IUnitOfWorkResolver work) =>
         {
            work.OnCommittedSuccessfully(() =>
            {
               Commits.Enqueue(tommand.Id);
               if(Commits.Count == 3) ThreeTommands.TrySetResult();
            });
            return Task.CompletedTask;
         });
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent((INumberTevent.Published tevent) => Tevents.Enqueue(tevent.SequenceNumber));
   }
}
