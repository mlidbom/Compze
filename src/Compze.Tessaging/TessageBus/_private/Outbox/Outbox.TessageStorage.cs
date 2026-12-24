using Compze.Internals.Contracts;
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
using Compze.Tessaging.Peers._private;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   partial class TessageStorage : ITessageStorage
   {
      // ReSharper disable once MemberHidesStaticFromOuterClass
      internal static void RegisterWith(IComponentRegistrar registrar)
         => registrar.Register(Singleton.For<ITessageStorage>()
                                        .CreatedBy((ITessagingSqlLayer.IOutboxSqlLayer sqlLayer, ITypeMap typeMap, TessagingSerializer serializer,
                                                    KnownPeerMap knownPeers, IComponentSet<ITessagingSqlLayer.IDomainDatabaseFailures> databaseFailures, TimeProvider clock)
                                                      => new TessageStorage(sqlLayer, typeMap, serializer, knownPeers, databaseFailures, clock)));

      readonly ITessagingSqlLayer.IOutboxSqlLayer _sqlLayer;
      readonly TimeProvider _clock;
      readonly ITypeMap _typeMap;
      readonly TessagingSerializer _serializer;
      readonly IReadOnlyList<ITessagingSqlLayer.IDomainDatabaseFailures> _databaseFailures;

      TessageStorage(ITessagingSqlLayer.IOutboxSqlLayer sqlLayer, ITypeMap typeMap, TessagingSerializer serializer, KnownPeerMap knownPeers,
                     IEnumerable<ITessagingSqlLayer.IDomainDatabaseFailures> databaseFailures, TimeProvider clock)
      {
         _databaseFailures = [..databaseFailures];
         _knownPeers = knownPeers;
         _sqlLayer = sqlLayer;
         _typeMap = typeMap;
         _clock = clock;
         _serializer = serializer;
      }

      public TransportTessage.Outgoing CreateWireRepresentation(ITessage tessage, TessageId deduplicationId) =>
         TransportTessage.Outgoing.Create(tessage, deduplicationId, _typeMap, _serializer);

      public void SaveTessage(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds, ITessagingSqlLayer.HeldDeliveries? heldFor = null)
      {
         if(heldFor != null) PrepareToHold(heldFor);
         using var save = new TransactionScope();
         _sqlLayer.SaveTessage(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds, heldFor));
         save.Complete();
      }

      public async Task SaveTessageAsync(TransportTessage.Outgoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds, ITessagingSqlLayer.HeldDeliveries? heldFor = null)
      {
         if(heldFor != null) PrepareToHold(heldFor);
         await TransactionScopeBX.ExecuteAsync(async () => await _sqlLayer.SaveTessageAsync(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds, heldFor), CancellationToken.None).caf()).caf();
      }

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

      public async Task<bool> TryMarkStrandedTessageAsReceivedAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken)
      {
         if(!await _sqlLayer.TryMarkStrandedTessageAsReceivedAsync(receiverId, sequenceNumber, cancellationToken).caf()) return false;
         this.Log().Warning($"Endpoint {receiverId.Value} said that it admitted the tessage at sequence number {sequenceNumber} of the delivery stream to it, which this endpoint stranded before it recorded its delivery: it is recorded as received now, and the stream goes on.");
         return true;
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

      public async Task<NumberingRoundResult> NumberCommittedTessagesAsync(int maxCount, CancellationToken cancellationToken)
      {
         var (result, resolutions) = await RetryDeadlockVictimAsync("numbering the committed outbox rows", () => RunNumberingRoundAsync(maxCount, cancellationToken), cancellationToken).caf();
         HeldTeventResolution.Log(resolutions);
         return result;
      }

      Task<(NumberingRoundResult Result, IReadOnlyCollection<HeldTeventResolution> Resolutions)> RunNumberingRoundAsync(int maxCount, CancellationToken cancellationToken) =>
         TransactionScopeBX.ExecuteAsync(async () =>
         {
            await _sqlLayer.LockDeliveryStreamCounterAsync(NumberingLockId, cancellationToken).caf();
            var bound = await _sqlLayer.GetUnnumberedUpperBoundAsync(cancellationToken).caf();
            if(bound == 0) return (NumberingRoundResult.Nothing, (IReadOnlyCollection<HeldTeventResolution>)[]);
            var (unnumbered, hasMore) = await ReadRowsOfWholeTessagesAsync(bound, maxCount, cancellationToken).caf();
            var numbered = new List<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)>();
            var stillHeld = new HashSet<(EndpointId ReceiverId, TessageId TessageId)>();
            var resolutions = new List<HeldTeventResolution>();
            //Each receiver's counter in the order of the receivers' ids: the one order every round locks them in.
            foreach(var receiverTessages in unnumbered.GroupBy(it => it.ReceiverId).OrderBy(it => it.Key.Value))
            {
               IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage> rows = [..receiverTessages];
               if(await GetHeldAmongAsync(receiverTessages.Key, rows, cancellationToken).caf() is { Count: > 0 } held)
               {
                  //Looked up while the round holds the numbering's lock, which ResolveHeldTeventsAsync relies on. What is held for a peer
                  //that hasn't advertised is numbered with the rest, and resolved when it has.
                  if(_knownPeers.FindAdvertisedPeer(receiverTessages.Key) is {} advertisedPeer)
                  {
                     var resolution = await ResolveAsync(advertisedPeer, held, cancellationToken).caf();
                     resolutions.Add(resolution);
                     rows = resolution.GetRowsToDeliver(rows);
                     if(rows.Count == 0) continue;
                  } else
                  {
                     stillHeld.UnionWith(held.Select(it => (receiverTessages.Key, it.TessageId)));
                  }
               }

               var lastAssigned = await _sqlLayer.LockDeliveryStreamCounterAsync(receiverTessages.Key, cancellationToken).caf();
               var numberedReceiverTessages = rows.Select((it, index) => new TransportTessage.Outgoing(it.TypeId, it.SerializedTessage, it.TessageId, lastAssigned + 1 + index)).ToList();
               await _sqlLayer.NumberAsync(receiverTessages.Key, [..numberedReceiverTessages.Select(it => (it.TessageId, it.DeliveryStreamSequenceNumber._assert().NotNull().Value))], lastAssigned + numberedReceiverTessages.Count, cancellationToken).caf();
               numbered.AddRange(numberedReceiverTessages.Select(it => (receiverTessages.Key, it)));
            }
            return (new NumberingRoundResult(numbered, stillHeld, hasMore), resolutions);
         });

      ///<summary>Reads the unnumbered rows for one round, in write order up to <paramref name="bound"/>: all the rows of each tessage<br/>
      /// that <paramref name="maxCount"/> rows have room for, and of the first one even if it has more. Also returns whether more remain.</summary>
      ///<remarks>A round never numbers only some of a tessage's rows. The next round would first number any tessage written earlier that<br/>
      /// has committed meanwhile, and the receivers of both would get them in opposite orders.</remarks>
      async Task<(IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage> Rows, bool HasMore)> ReadRowsOfWholeTessagesAsync(long bound, int maxCount, CancellationToken cancellationToken)
      {
         for(var limit = maxCount;; limit *= 2)
         {
            var rows = await _sqlLayer.GetUnnumberedTessagesUpToAsync(bound, limit + 1, cancellationToken).caf();
            if(rows.Count <= limit) return (rows, HasMore: false);

            var firstBeyondLimit = rows[limit].TessageId;
            var rowsOfWholeTessages = rows.TakeWhile(it => it.TessageId != firstBeyondLimit).ToList();
            if(rowsOfWholeTessages.Count > 0) return (rowsOfWholeTessages, HasMore: true);
         }
      }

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

      public async Task<IReadOnlyList<(EndpointId PeerId, long Count)>> StartAsync()
      {
         await _sqlLayer.InitAsync().caf();
         var heldCounts = await _sqlLayer.CountHeldTeventsAsync(CancellationToken.None).caf();
         if(heldCounts.Count > 0) _canHaveHeldTevents = true;
         return heldCounts;
      }
   }
}
