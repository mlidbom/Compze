using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.TransactionsBX;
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
                                        .CreatedBy((ITessagingSqlLayer.IOutboxSqlLayer sqlLayer, ITypeMap typeMap, TessagingSerializer serializer,
                                                    IComponentSet<ITessagingSqlLayer.IDomainDatabaseFailures> databaseFailures, TimeProvider clock)
                                                      => new TessageStorage(sqlLayer, typeMap, serializer, databaseFailures, clock)));

      readonly ITessagingSqlLayer.IOutboxSqlLayer _sqlLayer;
      readonly TimeProvider _clock;
      readonly ITypeMap _typeMap;
      readonly TessagingSerializer _serializer;
      readonly IReadOnlyList<ITessagingSqlLayer.IDomainDatabaseFailures> _databaseFailures;

      TessageStorage(ITessagingSqlLayer.IOutboxSqlLayer sqlLayer, ITypeMap typeMap, TessagingSerializer serializer,
                     IEnumerable<ITessagingSqlLayer.IDomainDatabaseFailures> databaseFailures, TimeProvider clock)
      {
         _databaseFailures = [..databaseFailures];
         _sqlLayer = sqlLayer;
         _typeMap = typeMap;
         _clock = clock;
         _serializer = serializer;
      }

      public TransportTessage.Outgoing CreateWireRepresentation(ITessage tessage, TessageId deduplicationId) =>
         TransportTessage.Outgoing.Create(tessage, deduplicationId, _typeMap, _serializer);

      public void SaveTessage(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds)
      {
         using var save = new TransactionScope();
         _sqlLayer.SaveTessage(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds));
         save.Complete();
      }

      public async Task SaveTessageAsync(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds) =>
         await TransactionScopeBX.ExecuteAsync(async () => await _sqlLayer.SaveTessageAsync(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds), CancellationToken.None).caf()).caf();

      public async Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken) =>
         await _sqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync(receiverId, sequenceNumber, cancellationToken).caf();

      public async Task MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId receiverId)
      {
         Argument.Assert(tessageIds.Count > 0);
         var marked = await RetryDeadlockVictimAsync("marking a batch received", () => _sqlLayer.MarkAsReceivedAsync(tessageIds, receiverId), CancellationToken.None).caf();
         if(marked != tessageIds.Count)
            this.Log().Info($"{tessageIds.Count - marked} of the {tessageIds.Count} tessages to endpoint {receiverId.Value} were already marked as received. Batch: {string.Join(", ", tessageIds)}");
      }

      public Task<int> DeleteReceivedTessagesExceptRequiredPredecessorsAsync(EndpointId receiverId, int maxCount, CancellationToken cancellationToken) =>
         RetryDeadlockVictimAsync("deleting received outbox tessages", () => TransactionScopeBX.ExecuteAsync(async () =>
         {
            var deletableTessageIds = await _sqlLayer.GetDeletableReceivedTessageIdsAsync(receiverId, maxCount, cancellationToken).caf();
            await _sqlLayer.DeleteReceivedTessagesAsync(receiverId, deletableTessageIds, cancellationToken).caf();
            return deletableTessageIds.Count;
         }), cancellationToken);

      public async Task MarkStrandedTessageAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken)
      {
         var recorded = await _sqlLayer.MarkStrandedTessageAsReceivedAsync(receiverId, sequenceNumber, cancellationToken).caf();
         State.Assert(recorded, $"Endpoint {receiverId.Value} said that it admitted the tessage at sequence number {sequenceNumber} of the delivery stream to it, a tessage this endpoint has not recorded as received, but no stranded tessage is there: this endpoint's record of the stream and the receiver's disagree.");
         this.Log().Warning($"Endpoint {receiverId.Value} said that it admitted the tessage at sequence number {sequenceNumber} of the delivery stream to it, which this endpoint stranded before it recorded its delivery: it is recorded as received now, and the stream goes on.");
      }

      public async Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId receiverId, Exception? exception, CancellationToken cancellationToken)
      {
         var failureReason = exception != null
                                ? $"{exception.GetType().Name}: {exception.Message}\n{exception.StackTrace}"
                                : "Unknown failure";

         await _sqlLayer.RecordDeliveryFailureAsync(tessageId, receiverId, failureReason, _clock.GetUtcNow().UtcDateTime, cancellationToken).caf();
      }

      public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken) =>
         await _sqlLayer.GetUndeliveredTessagesForEndpointAsync(endpointId, cancellationToken).caf();

      public async Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
         await _sqlLayer.StrandUndeliveredTessagesAsync(endpointId, tessageIds, cancellationToken).caf();

      ///<summary>Reserved counter row locked first to serialize numbering rounds across endpoint processes.<br/>
      /// No receiver uses this identifier.</summary>
      static readonly EndpointId NumberingLockId = new(new Guid("5e9a7c1e-0b4f-4d55-9a37-1c0f6a2b8d01"));

      public Task<IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)>> NumberCommittedTessagesAsync(int maxCount, CancellationToken cancellationToken) =>
         RetryDeadlockVictimAsync("numbering the committed outbox rows", () => RunNumberingRoundAsync(maxCount, cancellationToken), cancellationToken);

      Task<IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)>> RunNumberingRoundAsync(int maxCount, CancellationToken cancellationToken) =>
         TransactionScopeBX.ExecuteAsync(async () =>
         {
            await _sqlLayer.LockDeliveryStreamCounterAsync(NumberingLockId, cancellationToken).caf();
            var bound = await _sqlLayer.GetUnnumberedUpperBoundAsync(cancellationToken).caf();
            if(bound == 0) return (IReadOnlyList<(EndpointId, TransportTessage.Outgoing)>)[];
            var unnumbered = await _sqlLayer.GetUnnumberedTessagesUpToAsync(bound, maxCount, cancellationToken).caf();
            var numbered = new List<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)>();
            //Each receiver's counter in the order of the receivers' ids: the one order every round locks them in.
            foreach(var receiverTessages in unnumbered.GroupBy(it => it.ReceiverId).OrderBy(it => it.Key.Value))
            {
               var lastAssigned = await _sqlLayer.LockDeliveryStreamCounterAsync(receiverTessages.Key, cancellationToken).caf();
               var numberedReceiverTessages = receiverTessages.Select((it, index) => new TransportTessage.Outgoing(it.TypeId, it.SerializedTessage, it.TessageId, lastAssigned + 1 + index)).ToList();
               await _sqlLayer.NumberAsync(receiverTessages.Key, [..numberedReceiverTessages.Select(it => (it.TessageId, it.DeliveryStreamSequenceNumber._assert().NotNull().Value))], lastAssigned + numberedReceiverTessages.Count, cancellationToken).caf();
               numbered.AddRange(numberedReceiverTessages.Select(it => (receiverTessages.Key, it)));
            }
            return numbered;
         });

      ///<summary>A deadlock victim has a known rollback. Retry the whole round in a fresh transaction, or the same<br/>
      /// acknowledged ids without posting again. A caller's ambient transaction cannot be restarted here.</summary>
      async Task<TResult> RetryDeadlockVictimAsync<TResult>(string operation, Func<Task<TResult>> attempt, CancellationToken stopping)
      {
         const int MaxAttempts = 5;
         for(var number = 1; ; number++)
         {
            try
            {
               return await attempt().caf();
            }
            catch(Exception failure) when(number < MaxAttempts && !stopping.IsCancellationRequested && Transaction.Current == null
                                          && _databaseFailures.FirstOrDefault(it => it.IsDeadlockVictim(failure)) is {} database)
            {
               this.Log().Warning(failure, $"{database.Engine} rolled back the transaction {operation} as a deadlock victim. Retrying, attempt {number + 1} of {MaxAttempts}.");
            }
         }
      }

      public async Task StartAsync() => await _sqlLayer.InitAsync().caf();
   }
}
