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
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

namespace Compze.Tessaging.InternalSpecifications;

///<summary>A sender's delivery stream sends, in one exchange, the run of consecutive tessages waiting at the head of its queue, up to<br/>
/// 100 tessages and a million characters of their bodies. Each fact saves the tessages it names, numbered from 1 in the order they<br/>
/// were saved, and starts a delivery stream that loads them all, unless the fact holds one back.</summary>
public class When_tessages_wait_in_a_delivery_stream
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

   [PCT] public async Task a_run_of_101_goes_out_as_100_and_then_1()
   {
      var exchanges = await DeliverAsync([..Enumerable.Range(0, 101).Select(_ => new MyExactlyOnceTommandSentInOrder())]);
      exchanges.Select(it => it.Positions.Count).Must().SequenceEqual([100, 1]);
   }

   [PCT] public async Task a_run_goes_out_with_at_most_a_million_characters_of_bodies_and_a_tessage_of_more_goes_alone()
   {
      var exchanges = await DeliverAsync([WithATextOf(400_000), WithATextOf(400_000), WithATextOf(400_000), WithATextOf(1_200_000), WithATextOf(10)]);
      exchanges.Select(it => it.ToString()).Must().SequenceEqual(["1 2", "3", "4", "5"]);
   }

   [PCT] public async Task a_tessage_not_yet_queued_ends_the_run_and_the_run_after_it_is_refused_whole_until_it_is_queued()
   {
      var exchanges = await DeliverAsync([..Enumerable.Range(0, 4).Select(_ => new MyExactlyOnceTommandSentInOrder())], heldBackUntilARefusal: 2);
      exchanges.Select(it => it.ToString()).Must().SequenceEqual(["1", "3 4 refused", "2 3 4"]);
   }

   static MyExactlyOnceTommandWithAText WithATextOf(int characters) => new() { Text = new string('x', characters) };

   ///<summary>One exchange of the delivery stream: the positions of the tessages it delivered, and whether the receiver refused them.</summary>
   sealed class Exchange
   {
      readonly bool _refused;

      internal Exchange(IReadOnlyList<int> positions, bool refused)
      {
         Positions = positions;
         _refused = refused;
      }

      internal IReadOnlyList<int> Positions { get; }
      public override string ToString() => string.Join(" ", Positions) + (_refused ? " refused" : "");
   }

   ///<summary>Saves <paramref name="tommands"/> for the receiver, has the outbox's numbering number them, and delivers them through a<br/>
   /// delivery stream that loads them all as it starts, but the one at the position <paramref name="heldBackUntilARefusal"/>, if given:<br/>
   /// that one is queued once the receiver has refused an exchange, as a round of the numbering that runs late queues its tessage,<br/>
   /// before the stream learns of the refusal. Asserts that the receiver handles each once, in the<br/>
   /// order they were saved, and that the sender records them all received. Answers the stream's exchanges.</summary>
   static async Task<IReadOnlyList<Exchange>> DeliverAsync(IReadOnlyList<Remotable.ExactlyOnce.Tommand> tommands, int? heldBackUntilARefusal = null)
   {
      await using var sendersHost = CurrentTestsEndpointHost.Create();
      await using var receiversHost = CurrentTestsEndpointHost.Create();
      var sender = sendersHost.RegisterEndpoint(new Sender());
      var receiver = new Receiver(tommands.Count);
      var target = receiversHost.RegisterEndpoint(receiver);
      await sendersHost.StartAsync();
      await receiversHost.StartAsync();

      var storage = sender.ServiceLocator.Resolve<Outbox.ITessageStorage>();
      foreach(var tommand in tommands) TransactionScopeBX.Execute(() => storage.SaveTessage(storage.CreateWireRepresentation(tommand, tommand.Id), [Receiver.Id]));
      var numbered = (await storage.NumberCommittedTessagesAsync(maxCount: tommands.Count, CancellationToken.None)).ToDictionary(it => it.Tessage.TessageId, it => it.Tessage);
      var positions = tommands.Select((tommand, index) => (tommand.Id, Position: index + 1)).ToDictionary(it => it.Id, it => it.Position);
      var heldBack = heldBackUntilARefusal is {} position ? tommands[position - 1] : null;

      var exchanges = new ConcurrentQueue<Exchange>();
      var refused = Signal();
      var heldBackQueued = Signal();
      var allRecorded = Signal();
      var recorded = 0;
      var poster = sender.ServiceLocator.Resolve<ITransportMessagePoster>();
      var posting = Posting.OfExactlyOnceTessages(async (batch, address, token) =>
      {
         var delivered = batch.Select(it => positions[it.Tessage.TessageId]).ToList();
         try
         {
            await poster.PostAsync(batch, address, token);
         }
         catch(PeerExchangeFailedException failure) when(failure.CallerException is DeliveryRefusedAwaitingItsPredecessorException)
         {
            exchanges.Enqueue(new Exchange(delivered, refused: true));
            refused.TrySetResult();
            if(heldBack != null) await heldBackQueued.Task.WaitAsync(Patience, token);
            throw;
         }
         exchanges.Enqueue(new Exchange(delivered, refused: false));
      });
      var observedStorage = new OutboxStorage(storage)
      {
         Backlog = backlog => [..backlog.Where(row => row.TessageId != heldBack?.Id)],
         MarkingAsReceived = async (ids, peer) =>
         {
            await storage.MarkAsReceivedAsync(ids, peer);
            if(Interlocked.Add(ref recorded, ids.Count) == tommands.Count) allRecorded.SetResult();
         }
      };
      using var queues = new BestEffortTeventQueues([], [], sender.ServiceLocator.Resolve<ITypeMap>(), new NullOpTessagesInFlightTracker());
      await using(var connection = DeliveryStreamConnection.New(sender, target.Address!, posting, sender.ServiceLocator.Resolve<IEndpointInformationQueryTransport>(), queues, observedStorage))
      {
         await connection.InitAsync(CancellationToken.None);
         connection.StartDelivery();
         if(heldBack != null)
         {
            await refused.Task.WaitAsync(Patience);
            connection.EnqueueForExactlyOnceDelivery(numbered[heldBack.Id]);
            heldBackQueued.SetResult();
         }
         await allRecorded.Task.WaitAsync(Patience);
         await receiver.AllCommitted.Task.WaitAsync(Patience);
      }

      receiver.Commits.Must().SequenceEqual(tommands.Select(it => it.Id));
      (await storage.GetUndeliveredTessagesForEndpointAsync(Receiver.Id, CancellationToken.None)).Must().BeEmpty();
      return [..exchanges];
   }

   static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

   sealed class Sender : ExactlyOnceEndpointDeclaration<Sender>, IEndpointIdentity
   {
      public static string Name => "WaitingTessagesSender";
      public static EndpointId Id { get; } = new(Guid.Parse("0b6f2a8e-4d1c-4f7a-9e35-2c8d71a4b690"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
   }

   sealed class Receiver : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      readonly int _tommands;

      internal Receiver(int tommands) => _tommands = tommands;

      public static string Name => "WaitingTessagesReceiver";
      public static EndpointId Id { get; } = new(Guid.Parse("6e1d9c47-8a25-4b3f-b0d2-95f4e8a7c613"));
      internal ConcurrentQueue<TessageId> Commits { get; } = new();
      internal TaskCompletionSource AllCommitted { get; } = Signal();
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) =>
         handle.ForTommand((MyExactlyOnceTommandSentInOrder tommand, IUnitOfWorkResolver work) => RecordOnCommit(tommand.Id, work))
               .ForTommand((MyExactlyOnceTommandWithAText tommand, IUnitOfWorkResolver work) => RecordOnCommit(tommand.Id, work));

      Task RecordOnCommit(TessageId id, IUnitOfWorkResolver work)
      {
         work.OnCommittedSuccessfully(() =>
         {
            Commits.Enqueue(id);
            if(Commits.Count == _tommands) AllCommitted.TrySetResult();
         });
         return Task.CompletedTask;
      }
   }
}
