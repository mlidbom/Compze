using Compze.Internals.Logging;
using Compze.Tessaging.Endpoints;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   ///<summary>Tells the log how many exactly-once tevents are held for each required peer: at the outbox's start, and as their number<br/>
   /// grows, which nothing limits.</summary>
   internal sealed class HeldTeventLog
   {
      ///<summary>The first number of tevents held for a peer that is worth a warning. Each tenfold of it is another.</summary>
      const long FirstWarningCount = 1_000;

      readonly IThreadShared<Dictionary<EndpointId, long>> _countsByPeer = IThreadShared.New(new Dictionary<EndpointId, long>());

      ///<param name="requiredPeerIds">The peers this endpoint requires.</param>
      ///<param name="heldCounts">What is held from before the start, also for peers that are no longer required.</param>
      internal void ReportStart(IReadOnlySet<EndpointId> requiredPeerIds, IReadOnlyList<(EndpointId PeerId, long Count)> heldCounts)
      {
         _countsByPeer.Locked(counts =>
         {
            foreach(var (peerId, count) in heldCounts) counts[peerId] = count;
         });
         var countsByPeer = heldCounts.ToDictionary(it => it.PeerId, it => it.Count);
         foreach(var peerId in requiredPeerIds)
            this.Log().Info($"Exactly-once tevents are held for the required peer {peerId} until it is discovered: {countsByPeer.GetValueOrDefault(peerId)} from before this start.");
         foreach(var (peerId, count) in heldCounts.Where(it => !requiredPeerIds.Contains(it.PeerId)))
            this.Log().Info($"{count} exactly-once tevent(s) are held from before this start for the peer {peerId}, which this endpoint no longer requires. Once it is discovered, those it subscribes to are delivered, and the rest are deleted.");
      }

      ///<summary>A unit of work committed <paramref name="count"/> tevents held for <paramref name="peerId"/>.</summary>
      internal void ReportHeld(EndpointId peerId, int count)
      {
         var (before, after) = _countsByPeer.Locked(counts =>
         {
            var previous = counts.GetValueOrDefault(peerId);
            return (previous, counts[peerId] = previous + count);
         });
         if(GetWarningLevel(after) > GetWarningLevel(before))
            this.Log().Warning($"{after} exactly-once tevents are held for the required peer {peerId}, which hasn't been discovered since this endpoint started. They are stored until it is, without a limit. If it will never come, stop requiring it.");
      }

      ///<summary>What was held for <paramref name="peerId"/> has been resolved.</summary>
      internal void ReportResolved(EndpointId peerId) => _countsByPeer.Locked(it => it.Remove(peerId));

      ///<summary>How many of the counts worth a warning <paramref name="count"/> has reached.</summary>
      static int GetWarningLevel(long count)
      {
         var level = 0;
         for(var warningCount = FirstWarningCount; count >= warningCount; warningCount *= 10) level++;
         return level;
      }
   }
}
