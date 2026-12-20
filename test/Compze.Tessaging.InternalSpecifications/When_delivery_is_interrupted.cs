using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._private.BestEffortDelivery;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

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
      await SaveAndNumberAsync(first, second);
      await AssertBacklogAsync((first.Id, 1), (second.Id, 2));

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
      var firstStorage = new OutboxStorage(storage)
      {
         MarkingAsReceived = async (ids, peer) =>
         {
            if(boundary == At.BeforeSenderMark) await HoldMarkAsync();
            await storage.MarkAsReceivedAsync(ids, peer);
            if(boundary == At.AfterSenderMark) await HoldMarkAsync();
         }
      };
      using var queues = new BestEffortTeventQueues([], [], sender.ServiceLocator.Resolve<ITypeMap>(), new NullOpTessagesInFlightTracker());
      await using(var firstConnection = DeliveryStreamConnection.New(sender, target.Address!, firstPoster, discovery, queues, firstStorage))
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
      await SaveAndNumberAsync(third);
      if(boundary is At.BeforeReceipt or At.AfterReceipt) await AssertBacklogAsync((first.Id, 1), (second.Id, 2), (third.Id, 3));
      else await AssertBacklogAsync((third.Id, 3));

      var replay = Posting.OfExactlyOnceTessages(async (batch, address, token) =>
      {
         exchanges.Enqueue(Described(batch));
         await poster.PostAsync(batch, address, token);
      });
      var recoveredStorage = new OutboxStorage(storage)
      {
         MarkingAsReceived = async (ids, peer) =>
         {
            await storage.MarkAsReceivedAsync(ids, peer);
            if(ids.Contains(third.Id)) thirdRecorded.SetResult();
         }
      };
      await using var next = DeliveryStreamConnection.New(sender, target.Address!, replay, discovery, queues, recoveredStorage);
      await next.InitAsync(CancellationToken.None);
      next.StartDelivery();
      await thirdRecorded.Task.WaitAsync(Patience);
      await receiver.ThreeTommands.Task.WaitAsync(Patience);
      receiver.Commits.Must().SequenceEqual([first.Id, second.Id, third.Id]);
      exchanges.Must().SequenceEqual(boundary is At.BeforeReceipt or At.AfterReceipt ? ["first second", "first second third"] : ["first second", "third"]);
      (await storage.GetUndeliveredTessagesForEndpointAsync(Receiver.Id, CancellationToken.None)).Must().BeEmpty();

      //Numbered before a stream starts, so that the stream loads them as its backlog, and its first exchange carries them all.
      async Task SaveAndNumberAsync(params MyExactlyOnceTommandWhoseHandlerKeepsFailing[] tommands)
      {
         foreach(var tommand in tommands) TransactionScopeBX.Execute(() => storage.SaveTessage(storage.CreateWireRepresentation(tommand, tommand.Id), [Receiver.Id]));
         await storage.NumberCommittedTessagesAsync(maxCount: tommands.Length, CancellationToken.None);
      }

      //Starting the first stream schedules a numbering round that can number the third tommand even after that stream stops.
      //What recovery loads is the committed backlog, whichever round assigned each number.
      async Task AssertBacklogAsync(params (TessageId Id, long? SequenceNumber)[] expected)
      {
         var backlog = await storage.GetUndeliveredTessagesForEndpointAsync(Receiver.Id, CancellationToken.None);
         backlog.Select(it => (it.TessageId, it.DeliveryStreamSequenceNumber)).Must().SequenceEqual(expected);
      }

      string Described(IReadOnlyList<(TransportTessage.Outgoing Tessage, long PredecessorSequenceNumber)> batch) =>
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
