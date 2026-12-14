using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.TransactionsCE;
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

      public IReadOnlyDictionary<EndpointId, long> SaveTessage(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds)
      {
         using var save = new TransactionScope();
         var sequences = _sqlLayer.SaveTessage(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds));
         save.Complete();
         return sequences;
      }

      public async Task<IReadOnlyDictionary<EndpointId, long>> SaveTessageAsync(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds) =>
         await TransactionScopeCe.ExecuteAsync(async () => await _sqlLayer.SaveTessageAsync(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds), CancellationToken.None).caf()).caf();

      public async Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken) =>
         await _sqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync(receiverId, sequenceNumber, cancellationToken).caf();

      public async Task MarkAsReceivedAsync(TessageId tessageId, EndpointId receiverId)
      {
         var result = await _sqlLayer.MarkAsReceivedAsync(tessageId, receiverId).caf();

         if(result == ITessagingSqlLayer.MarkAsReceivedResult.WasAlreadyMarked)
         {
            this.Log().Info($"Tessage {tessageId} to endpoint {receiverId.Value} was already marked as received.");
         }
      }

      public async Task MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId receiverId)
      {
         if(tessageIds.Count == 1)
         {
            await MarkAsReceivedAsync(tessageIds[0], receiverId).caf();
            return;
         }

         await TransactionScopeCe.ExecuteAsync(async () =>
         {
            foreach(var tessageId in tessageIds) await MarkAsReceivedAsync(tessageId, receiverId).caf();
         }).caf();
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

      ///<summary>The row of the counters' table whose lock a numbering takes first, so that the outbox's numberings run one after<br/>
      /// another, in this process and any other of the endpoint's.</summary>
      static readonly EndpointId TheNumberingsLock = new(new Guid("5e9a7c1e-0b4f-4d55-9a37-1c0f6a2b8d01"));

      //wip: the counter-lock study's third prototype: a round's numbering in one command.
      public async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>> NumberTheCommittedAsync(int most, CancellationToken cancellationToken) =>
         await TransactionScopeCe.ExecuteAsync(async () => await _sqlLayer.NumberInOneCommandAsync(TheNumberingsLock, most, cancellationToken).caf()).caf();

      //wip: the counter-lock study's third prototype: a unit of work's rows, and their numbering when no one else is numbering, in one command.
      public async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> SaveAndTryToNumberAsync(IReadOnlyList<(TransportTessage.OutGoing Tessage, IReadOnlyList<EndpointId> Receivers)> tessages, int most) =>
         await TransactionScopeCe.ExecuteAsync(async () => await _sqlLayer.SaveAndTryToNumberInOneCommandAsync([..tessages.Select(it => new ITessagingSqlLayer.OutboxTessageWithReceivers(it.Tessage.Body, it.Tessage.Type, it.Tessage.TessageId, it.Receivers))], TheNumberingsLock, most, CancellationToken.None).caf()).caf();

      public async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>?> TryNumberInTheUnitOfWorkAsync(int most, CancellationToken cancellationToken) =>
         await _sqlLayer.TryLockTheCounterOfAsync(TheNumberingsLock, cancellationToken).caf()
            ? await NumberHoldingTheNumberingsLockAsync(most, cancellationToken).caf()
            : null;

      async Task<IReadOnlyList<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>> NumberHoldingTheNumberingsLockAsync(int most, CancellationToken cancellationToken)
      {
         //The bound in a statement of its own, before the rows: every row written before the bound's was committed when the bound was
         //read, so a unit of work that committed before another wrote its rows is numbered no later than that one.
         var bound = await _sqlLayer.GetTheBoundOfTheUnnumberedAsync(cancellationToken).caf();
         if(bound == 0) return [];
         var unnumbered = await _sqlLayer.GetTheUnnumberedUpToAsync(bound, most, cancellationToken).caf();
         var numbered = new List<(EndpointId ReceiverId, ITessagingSqlLayer.UndeliveredTessage Tessage)>();
         //Each receiver's counter in the order of the receivers' ids: the one order in which every numbering locks them.
         foreach(var ofAReceiver in unnumbered.GroupBy(it => it.ReceiverId).OrderBy(it => it.Key.Value))
         {
            var lastAssigned = await _sqlLayer.LockTheCounterOfAsync(ofAReceiver.Key, cancellationToken).caf();
            var itsNumbered = ofAReceiver.Select((it, index) => new ITessagingSqlLayer.UndeliveredTessage(it.Tessage.TessageId, lastAssigned + 1 + index, it.Tessage.TypeId, it.Tessage.SerializedTessage)).ToList();
            await _sqlLayer.NumberAsync(ofAReceiver.Key, [..itsNumbered.Select(it => (it.TessageId, it.DeliveryStreamSequenceNumber!.Value))], lastAssigned + itsNumbered.Count, cancellationToken).caf();
            numbered.AddRange(itsNumbered.Select(it => (ofAReceiver.Key, it)));
         }
         return numbered;
      }

      ///<remarks>Creates the numbering's lock row, which a unit of work's try to number needs, since a try never waits.</remarks>
      public async Task StartAsync()
      {
         await _sqlLayer.InitAsync().caf();
         await TransactionScopeCe.ExecuteAsync(async () => await _sqlLayer.LockTheCounterOfAsync(TheNumberingsLock, CancellationToken.None).caf()).caf();
      }
   }
}
