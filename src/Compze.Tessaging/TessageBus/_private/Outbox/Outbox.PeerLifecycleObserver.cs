using Compze.Internals.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Threading.Tasks;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Peers;
using Compze.Tessaging.Peers._internal;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging._private.Routing;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   ///<summary>Reconciles pending deliveries with each peer advertisement. If a peer drops a subscription or handler,<br/>
   /// the outbox marks the affected undelivered tessages as stranded. They remain stored and visible until explicitly<br/>
   /// resolved. A newly discovered peer cannot have pending deliveries because binding requires a known peer. Once the<br/>
   /// advertisement is in effect, it resolves the tevents that the outbox holds for the peer.</summary>
   ///<remarks><see cref="IPeerRegistry.RecordAdvertisementAsync"/> notifies observers before persisting the advertisement<br/>
   /// and before the connection loads its recovery backlog. Recheck every replacement because a concurrent publication<br/>
   /// using the previous advertisement can commit after reconciliation.<br/>
   /// Restoring a subscription cannot resume delivery of stranded tessages. Later tessages may already have arrived,<br/>
   /// so resuming would violate delivery order. Sending a stranded tessage again is an administrative act, designed to give it<br/>
   /// a new sequence number at the end of its pair's stream: see "The later acts, in outline" in<br/>
   /// <c>src/Compze.Tessaging/dev_docs/TODO/tessaging-administration-bus.md</c>.</remarks>
   internal class PeerLifecycleObserver : IPeerLifecycleObserver
   {
      readonly ITessageStorage _storage;
      readonly TeventTypeClosures _teventTypeClosures;
      readonly HeldTeventLog _heldTeventLog;

      internal PeerLifecycleObserver(ITessageStorage storage, TeventTypeClosures teventTypeClosures, HeldTeventLog heldTeventLog)
      {
         _heldTeventLog = heldTeventLog;
         _storage = storage;
         _teventTypeClosures = teventTypeClosures;
      }

      public async Task PeerDiscoveredAsync(KnownPeer peer, CancellationToken cancellationToken)
      {
         //The registry notifies observers outside any transaction. Only a known peer can have stranded rows,
         //so the recovery backlog covers every possible binding at first discovery. Tevents held for a required peer aren't in it:
         //they are bound only once its advertisement is stored, so a crash can't leave one bound to a peer this endpoint doesn't know.
         var existingDeliveries = await _storage.GetUndeliveredTessagesForEndpointAsync(peer.Id, cancellationToken).caf();
         State.Assert(existingDeliveries.Count == 0,
                      $"First contact with peer {peer.Id}, but {existingDeliveries.Count} tessage(s) are already bound to its identity (types: {FormatDistinctTypeNames(existingDeliveries.Select(it => it.TypeId))}). "
                          + $"These rows violate the binding invariant. A tessage can be bound to a peer only after its first advertisement is recorded. Before that, a tevent can only be held for it.");
      }

      public async Task AdvertisementInEffectAsync(KnownPeer peer, CancellationToken cancellationToken)
      {
         await _storage.ResolveHeldTeventsAsync(peer, cancellationToken).caf();
         _heldTeventLog.ReportResolved(peer.Id);
      }

      public async Task<bool> PeerAdvertisementReplacedAsync(KnownPeer previous, KnownPeer current, CancellationToken cancellationToken)
      {
         //The registry notifies with no ambient transaction (see IPeerLifecycleObserver): the read runs in no transaction, and only
         //a genuine shrink proceeds to the stranding below, in a transaction of its own.
         var undelivered = await _storage.GetUndeliveredTessagesForEndpointAsync(current.Id, cancellationToken).caf();
         if(undelivered.Count == 0) return false;

         List<ITessagingSqlLayer.UndeliveredTessage> renouncedTevents = [], unsupportedTommands = [];
         foreach(var tessage in undelivered)
         {
            var tessageType = tessage.TypeId.Type;
            if(tessageType.Is<ITevent>())
            {
               //The peer's advertisement leaves out the subscriptions this endpoint doesn't map. The row may have been published
               //by an earlier run of this endpoint, which mapped more, so it is asserted again that whatever subscription matches
               //it resolves here: otherwise a subscription left out could strand the tevent.
               _teventTypeClosures.AssertTypeClosureMapped(tessageType);
               if(!current.SubscribesToTeventsOf(tessageType)) renouncedTevents.Add(tessage);
            } else if(!current.Handles(tessageType))
            {
               unsupportedTommands.Add(tessage);
            }
         }

         if(renouncedTevents.Count == 0 && unsupportedTommands.Count == 0) return false;

         //One transaction for both kinds: the stranding commits or rolls back whole. A row received between
         //the unenlisted read above and this transaction is left alone - the strand statements skip received rows.
         await TransactionScopeBX.ExecuteAsync(async () =>
         {
            await StrandRenouncedTeventsAsync().caf();
            await StrandUnsupportedTommandsAsync().caf();
            cancellationToken.ThrowIfCancellationRequested();
         }).caf();
         return true;

         async Task StrandRenouncedTeventsAsync()
         {
            if(renouncedTevents.Count == 0) return;
            await _storage.StrandUndeliveredTessagesAsync(current.Id, [..renouncedTevents.Select(it => it.TessageId)], cancellationToken).caf();
            this.Log().Warning($"Peer {current.Id}'s replaced advertisement no longer subscribes to the type(s) of {renouncedTevents.Count} undelivered tevent(s) bound to it. They lost their audience by that audience's own choice and are stranded: stored, visible, and not delivered, awaiting explicit resolution. Types: {FormatDistinctTypeNames(renouncedTevents.Select(it => it.TypeId))}.");
         }

         async Task StrandUnsupportedTommandsAsync()
         {
            if(unsupportedTommands.Count == 0) return;
            await _storage.StrandUndeliveredTessagesAsync(current.Id, [..unsupportedTommands.Select(it => it.TessageId)], cancellationToken).caf();
            this.Log().Warning($"Peer {current.Id}'s replaced advertisement no longer handles the type(s) of {unsupportedTommands.Count} undelivered tommand(s) bound to it - someone commanded an action that now has no handler there, almost certainly a deployment error. They are stranded: stored, visible, and not delivered, awaiting explicit resolution. Types: {FormatDistinctTypeNames(unsupportedTommands.Select(it => it.TypeId))}.");
         }
      }

      static string FormatDistinctTypeNames(IEnumerable<TypeId> typeIds) => string.Join(", ", typeIds.Select(it => it.Type.FullName).Distinct());
   }
}
