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
         Argument.Assert(tessageIds.Count > 0);
         var marked = await RetryDeadlockVictimAsync("marking a batch received", () => TransactionScopeBX.ExecuteAsync(async () =>
         {
            var marked = await _sqlLayer.MarkAsReceivedAsync(tessageIds, receiverId).caf();
            await ForgetWhatNoPredecessorNeedsAsync(receiverId).caf();
            return marked;
         }), CancellationToken.None).caf();
         if(marked != tessageIds.Count)
            this.Log().Info($"{tessageIds.Count - marked} of the {tessageIds.Count} tessages to endpoint {receiverId.Value} were already marked as received. Batch: {string.Join(", ", tessageIds)}");
      }

      ///<summary>How many received tessages one acknowledgement forgets at most: a few more than its batch, as a rule. More are left<br/>
      /// only by an endpoint whose rows were kept before, which the acknowledgements after forget in turn.</summary>
      const int MostForgottenAtOnce = 500;

      ///<summary>Deletes the receiver's received tessages that no delivery's declared predecessor can need any more, so that the<br/>
      /// outbox keeps only what it still owes, and the one received row of each receiver that the next declared predecessor may be:<br/>
      /// see <see cref="ITessagingSqlLayer.IOutboxSqlLayer.GetTheReceivedTessagesNoPredecessorNeedsAsync"/>.</summary>
      async Task ForgetWhatNoPredecessorNeedsAsync(EndpointId receiverId)
      {
         var forgettable = await _sqlLayer.GetTheReceivedTessagesNoPredecessorNeedsAsync(receiverId, MostForgottenAtOnce, CancellationToken.None).caf();
         await _sqlLayer.ForgetAsync(receiverId, forgettable, CancellationToken.None).caf();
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

         await _sqlLayer.RecordDeliveryFailureAsync(tessageId, receiverId, failureReason, _clock.GetUtcNow().UtcDateTime, cancellationToken).caf();
      }

      public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken) =>
         await _sqlLayer.GetUndeliveredTessagesForEndpointAsync(endpointId, cancellationToken).caf();

      public async Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
         await _sqlLayer.StrandUndeliveredTessagesAsync(endpointId, tessageIds, cancellationToken).caf();

      ///<summary>The row of the counters' table whose lock a round of the numbering takes first, so that the rounds run one at a<br/>
      /// time, in this process and any other of the endpoint's. No receiver has its id.</summary>
      static readonly EndpointId TheLockOfTheRounds = new(new Guid("5e9a7c1e-0b4f-4d55-9a37-1c0f6a2b8d01"));

      public Task<IReadOnlyList<(EndpointId ReceiverId, TransportTessage.OutGoing Tessage)>> NumberTheCommittedAsync(int most, CancellationToken cancellationToken) =>
         RetryDeadlockVictimAsync("numbering the committed outbox rows", () => NumberOneRoundAsync(most, cancellationToken), cancellationToken);

      Task<IReadOnlyList<(EndpointId ReceiverId, TransportTessage.OutGoing Tessage)>> NumberOneRoundAsync(int most, CancellationToken cancellationToken) =>
         TransactionScopeBX.ExecuteAsync(async () =>
         {
            await _sqlLayer.LockTheCounterOfAsync(TheLockOfTheRounds, cancellationToken).caf();
            var bound = await _sqlLayer.GetTheBoundOfTheUnnumberedAsync(cancellationToken).caf();
            if(bound == 0) return (IReadOnlyList<(EndpointId, TransportTessage.OutGoing)>)[];
            var unnumbered = await _sqlLayer.GetTheUnnumberedUpToAsync(bound, most, cancellationToken).caf();
            var numbered = new List<(EndpointId ReceiverId, TransportTessage.OutGoing Tessage)>();
            //Each receiver's counter in the order of the receivers' ids: the one order every round locks them in.
            foreach(var ofAReceiver in unnumbered.GroupBy(it => it.ReceiverId).OrderBy(it => it.Key.Value))
            {
               var lastAssigned = await _sqlLayer.LockTheCounterOfAsync(ofAReceiver.Key, cancellationToken).caf();
               var itsNumbered = ofAReceiver.Select((it, index) => new TransportTessage.OutGoing(it.TypeId, it.SerializedTessage, it.TessageId, lastAssigned + 1 + index)).ToList();
               await _sqlLayer.NumberAsync(ofAReceiver.Key, [..itsNumbered.Select(it => (it.TessageId, it.DeliveryStreamSequenceNumber._assert().NotNull().Value))], lastAssigned + itsNumbered.Count, cancellationToken).caf();
               numbered.AddRange(itsNumbered.Select(it => (ofAReceiver.Key, it)));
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
