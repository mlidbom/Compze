using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport;
using System.Transactions;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.Tessaging.TessageBus._internal;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   internal class TessageStorage : ITessageStorage
   {
      // ReSharper disable once MemberHidesStaticFromOuterClass
      internal static void RegisterWith(IComponentRegistrar registrar)
         => registrar.Register(Singleton.For<ITessageStorage>()
                                        .CreatedBy((ITessagingSqlLayer.IOutboxSqlLayer sqlLayer, ITypeMap typeMap, ITessagingSerializer serializer)
                                                      => new TessageStorage(sqlLayer, typeMap, serializer)));

      readonly ITessagingSqlLayer.IOutboxSqlLayer _sqlLayer;
      readonly ITypeMap _typeMap;
      readonly ITessagingSerializer _serializer;

      TessageStorage(ITessagingSqlLayer.IOutboxSqlLayer sqlLayer, ITypeMap typeMap, ITessagingSerializer serializer)
      {
         _sqlLayer = sqlLayer;
         _typeMap = typeMap;
         _serializer = serializer;
      }

      public TransportTessage.OutGoing TheWireRepresentationOf(ITessage tessage, TessageId dedupId) =>
         TransportTessage.OutGoing.Create(tessage, dedupId, _typeMap, _serializer);

      public void SaveTessage(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds)
      {
         using var save = new TransactionScope();
         _sqlLayer.SaveTessage(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds));
         save.Complete();
      }

      public async Task SaveTessageAsync(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds) =>
         await TransactionScopeBX.ExecuteAsync(async () => await _sqlLayer.SaveTessageAsync(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds), CancellationToken.None).caf()).caf();

      public async Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken) =>
         await _sqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync(receiverId, sequenceNumber, cancellationToken).caf();

      public async Task MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId receiverId)
      {
         if(tessageIds.Count == 1)
         {
            await MarkOneAsReceivedAsync(tessageIds[0], receiverId).caf();
            return;
         }

         //performance: one update for each tessage, a round trip each. On SQL Server on threadripper that is 2 to 3 ms a tessage, which
         //   decides what a delivery stream gets through (taking-the-sequence-from-committed-rows, 2026-12-14). One update of the whole
         //   batch's rows would make marking a batch cost little more than marking one tessage.
         await TransactionScopeBX.ExecuteAsync(async () =>
         {
            foreach(var tessageId in tessageIds) await MarkOneAsReceivedAsync(tessageId, receiverId).caf();
         }).caf();
      }

      async Task MarkOneAsReceivedAsync(TessageId tessageId, EndpointId receiverId)
      {
         var result = await _sqlLayer.MarkAsReceivedAsync(tessageId, receiverId).caf();

         if(result == ITessagingSqlLayer.MarkAsReceivedResult.WasAlreadyMarked)
         {
            this.Log().Info($"Tessage {tessageId} to endpoint {receiverId.Value} was already marked as received.");
         }
      }

      public async Task RecordTheStrandedTessageAtAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken)
      {
         var recorded = await _sqlLayer.RecordTheStrandedTessageAtAsReceivedAsync(receiverId, sequenceNumber, cancellationToken).caf();
         State.Assert(recorded, $"Endpoint {receiverId.Value} said that it admitted the tessage at sequence number {sequenceNumber} of the delivery stream to it, a tessage this endpoint has not recorded as received, but no stranded tessage is there: this endpoint's record of the stream and the receiver's disagree.");
         this.Log().Warning($"Endpoint {receiverId.Value} said that it admitted the tessage at sequence number {sequenceNumber} of the delivery stream to it, which this endpoint stranded before it recorded its delivery: it is recorded as received now, and the stream goes on.");
      }

      public async Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId receiverId, Exception? exception, CancellationToken cancellationToken)
      {
         var failureReason = exception != null
                                ? $"{exception.GetType().Name}: {exception.Message}\n{exception.StackTrace}"
                                : "Unknown failure";

         await _sqlLayer.RecordDeliveryFailureAsync(tessageId, receiverId, failureReason, cancellationToken).caf();
      }

      public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken) =>
         await _sqlLayer.GetUndeliveredTessagesForEndpointAsync(endpointId, cancellationToken).caf();

      public async Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
         await _sqlLayer.StrandUndeliveredTessagesAsync(endpointId, tessageIds, cancellationToken).caf();

      ///<summary>The row of the counters' table whose lock a round of the numbering takes first, so that the rounds run one at a<br/>
      /// time, in this process and any other of the endpoint's. No receiver has its id.</summary>
      static readonly EndpointId TheLockOfTheRounds = new(new Guid("5e9a7c1e-0b4f-4d55-9a37-1c0f6a2b8d01"));

      public async Task<IReadOnlyList<(EndpointId ReceiverId, TransportTessage.OutGoing Tessage)>> NumberTheCommittedAsync(int most, CancellationToken cancellationToken) =>
         await TransactionScopeBX.ExecuteAsync(async () =>
         {
            var wip = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
            await _sqlLayer.LockTheCounterOfAsync(TheLockOfTheRounds, cancellationToken).caf();
            Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("round, its lock", wip);
            wip = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
            var bound = await _sqlLayer.GetTheBoundOfTheUnnumberedAsync(cancellationToken).caf();
            Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("round, the bound", wip);
            if(bound == 0) return (IReadOnlyList<(EndpointId, TransportTessage.OutGoing)>)[];
            wip = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
            var unnumbered = await _sqlLayer.GetTheUnnumberedUpToAsync(bound, most, cancellationToken).caf();
            Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("round, the rows", wip, unnumbered.Count);
            wip = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
            var numbered = new List<(EndpointId ReceiverId, TransportTessage.OutGoing Tessage)>();
            //Each receiver's counter in the order of the receivers' ids: the one order every round locks them in.
            foreach(var ofAReceiver in unnumbered.GroupBy(it => it.ReceiverId).OrderBy(it => it.Key.Value))
            {
               var wipStep = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
               var lastAssigned = await _sqlLayer.LockTheCounterOfAsync(ofAReceiver.Key, cancellationToken).caf();
               Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("round, numbering: the counter", wipStep);
               var itsNumbered = ofAReceiver.Select((it, index) => new TransportTessage.OutGoing(it.TypeId, it.SerializedTessage, it.TessageId, lastAssigned + 1 + index)).ToList();
               wipStep = Compze.Tessaging._private.Diagnostics.WipStepTimings.Start();
               await _sqlLayer.NumberAsync(ofAReceiver.Key, [..itsNumbered.Select(it => (it.TessageId, it.DeliveryStreamSequenceNumber._assert().NotNull().Value))], lastAssigned + itsNumbered.Count, cancellationToken).caf();
               Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("round, numbering: the update", wipStep, itsNumbered.Count);
               numbered.AddRange(itsNumbered.Select(it => (ofAReceiver.Key, it)));
            }
            Compze.Tessaging._private.Diagnostics.WipStepTimings.Stop("round, the numbering", wip, numbered.Count);
            return numbered;
         }).caf();

      public async Task StartAsync() => await _sqlLayer.InitAsync().caf();
   }
}
