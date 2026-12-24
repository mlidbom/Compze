using System.Collections.Concurrent;
using Compze.Internals.Contracts;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Peers;
using Compze.Tessaging.Peers._private;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   ///<summary>The tevents held for required peers: see<br/>
   /// <c>src/Compze.Tessaging/dev_docs/holding-exactly-once-tevents-for-required-peers.md</c>.</summary>
   partial class TessageStorage
   {
      ///<summary>Maximum held tevents resolved in one transaction, which holds the numbering's lock: as many as a round numbers rows.</summary>
      const int MaxHeldTeventsPerBatch = 500;

      readonly KnownPeerMap _knownPeers;
      readonly IThreadShared<HashSet<Guid>> _storedTypeClosureIds = IThreadShared.New(new HashSet<Guid>());
      readonly ConcurrentDictionary<Guid, TeventTypeClosure> _typeClosures = new();

      ///<summary>Whether any mark can exist: some did when the outbox started, or this process has written one. False for an endpoint that<br/>
      /// requires nobody, whose rounds then never look for marks. Set before a mark is written, so a round that has read a held row sees it set.</summary>
      volatile bool _canHaveHeldTevents;

      ///<summary>Stores the type closure that the marks of <paramref name="heldFor"/> refer to, once for each type closure and process.</summary>
      ///<remarks>In no transaction of the caller's: units of work that hold tevents of one type for the first time would otherwise wait<br/>
      /// for each other's commits. A type closure that no mark refers to, as after a rollback, does no harm.</remarks>
      void PrepareToHold(ITessagingSqlLayer.HeldDeliveries heldFor)
      {
         _canHaveHeldTevents = true;
         _storedTypeClosureIds.Locked(stored =>
         {
            if(stored.Contains(heldFor.TypeClosure.Id)) return;
            TransactionScopeBX.SuppressAmbient(() => _sqlLayer.StoreTypeClosure(heldFor.TypeClosure));
            stored.Add(heldFor.TypeClosure.Id);
         });
      }

      ///<remarks>Every transaction here locks the numbering row first, as every numbering round does. The peer's advertisement was in effect<br/>
      /// before this began. So a round that numbered a held row to the peer without resolving it, since it saw no advertisement, had the<br/>
      /// lock before this did, and this sees its row. A round that has the lock later sees the advertisement, and resolves its rows itself.<br/>
      /// So once this has completed, no row to the peer that has a number is held, and its delivery stream can start.</remarks>
      ///<remarks>When nothing is held for the peer, this waits for no lock, and so for no round. A round may then still be numbering tessages<br/>
      /// bound to the peer, as its delivery stream starts and loads its backlog: see <see cref="NumberingRoundResult.DeliverableTessages"/>.</remarks>
      public async Task ResolveHeldTeventsAsync(KnownPeer peer, CancellationToken cancellationToken)
      {
         //No lock for this read: a mark commits with its row, so the mark of every row that a round has numbered is there to be read.
         if(!_canHaveHeldTevents || (await _sqlLayer.GetHeldTeventsAsync(peer.Id, maxCount: 1, cancellationToken).caf()).Count == 0) return;

         var resolutions = new List<HeldTeventResolution>();
         do
         {
            cancellationToken.ThrowIfCancellationRequested();
            resolutions.Add(await RetryDeadlockVictimAsync("resolving the tevents held for a required peer", ResolveBatchAsync, cancellationToken).caf());
         } while(resolutions[^1].Count == MaxHeldTeventsPerBatch);
         HeldTeventResolution.Log(resolutions);

         Task<HeldTeventResolution> ResolveBatchAsync() =>
            TransactionScopeBX.ExecuteAsync(async () =>
            {
               await _sqlLayer.LockDeliveryStreamCounterAsync(NumberingLockId, cancellationToken).caf();
               return await ResolveAsync(peer, await _sqlLayer.GetHeldTeventsAsync(peer.Id, MaxHeldTeventsPerBatch, cancellationToken).caf(), cancellationToken).caf();
            });
      }

      ///<summary>Decides what becomes of <paramref name="heldTevents"/>, held for <paramref name="peer"/>, by its advertisement, and carries it<br/>
      /// out in the ambient transaction, which holds the numbering's lock.</summary>
      async Task<HeldTeventResolution> ResolveAsync(KnownPeer peer, IReadOnlyList<ITessagingSqlLayer.HeldTevent> heldTevents, CancellationToken cancellationToken)
      {
         var resolution = new HeldTeventResolution(peer);
         foreach(var ofType in heldTevents.GroupBy(it => (it.TypeId, it.TypeClosureId)))
         {
            var typeClosure = await GetTypeClosureAsync(ofType.Key.TypeClosureId, cancellationToken).caf();
            var outcome = HeldTeventResolution.Decide(peer, ofType.Key.TypeId.Type, typeClosure, _typeMap);
            foreach(var tevent in ofType) resolution.Add(tevent, outcome);
         }

         await _sqlLayer.DeleteUndeliveredTessagesAsync(peer.Id, resolution.GetTessageIds(HeldTeventResolution.Outcome.Deleted), cancellationToken).caf();
         await _sqlLayer.StrandUndeliveredTessagesAsync(peer.Id, resolution.GetTessageIds(HeldTeventResolution.Outcome.Stranded), cancellationToken).caf();
         await _sqlLayer.DeleteHeldTeventMarksAsync(peer.Id, resolution.GetTessageIds(), cancellationToken).caf();
         return resolution;
      }

      async Task<TeventTypeClosure> GetTypeClosureAsync(Guid typeClosureId, CancellationToken cancellationToken)
      {
         if(_typeClosures.TryGetValue(typeClosureId, out var known)) return known;

         var stored = new TeventTypeClosure(await _sqlLayer.GetTypeClosureTypeIdsAsync(typeClosureId, cancellationToken).caf());
         State.Assert(stored.Id == typeClosureId, $"The outbox holds tevents published with the type closure {typeClosureId}, which is not stored as it was. Without it, nothing can tell whether the peer they are held for subscribes to them.");
         return _typeClosures.GetOrAdd(typeClosureId, stored);
      }

      ///<summary>Reads which of <paramref name="rows"/>, all to <paramref name="receiverId"/>, are held for it.</summary>
      ///<remarks>In a statement of its own, after the one that read the rows: a mark commits with its row, so it is there to be read now.</remarks>
      async Task<IReadOnlyList<ITessagingSqlLayer.HeldTevent>> GetHeldAmongAsync(EndpointId receiverId, IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage> rows, CancellationToken cancellationToken) =>
         _canHaveHeldTevents ? await _sqlLayer.GetHeldTeventsAmongAsync(receiverId, [..rows.Select(it => it.TessageId)], cancellationToken).caf() : [];
   }
}
