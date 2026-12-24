using Compze.Internals.Logging;
using Compze.Tessaging.Peers;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   ///<summary>What becomes of tevents held for a required peer, by the peer's advertisement.</summary>
   sealed class HeldTeventResolution
   {
      ///<summary>What becomes of one held tevent.</summary>
      internal enum Outcome
      {
         ///<summary>The peer subscribes to it: it is delivered, like any tevent bound to the peer.</summary>
         Bound,

         ///<summary>The peer's advertisement could match the type as it was published, but doesn't match it as it is now. It isn't<br/>
         /// delivered, and stays stored, like a bound tevent whose peer comes back without the subscription.</summary>
         Stranded,

         ///<summary>The peer doesn't subscribe to it. The only outcome that deletes a tevent.</summary>
         Deleted
      }

      ///<summary>Decides by today's types first, so that a type that has gained an interface the peer subscribes through is delivered.</summary>
      internal static Outcome Decide(KnownPeer peer, Type publishedWrapperType, TeventTypeClosure typeClosureAtPublication, ITypeMap typeMap) =>
         peer.SubscribesToTeventsOf(publishedWrapperType)
            ? Outcome.Bound
            : typeClosureAtPublication.CouldBeMatchedByAnyOf(peer.HandledTessageTypes, typeMap)
               ? Outcome.Stranded
               : Outcome.Deleted;

      readonly KnownPeer _peer;
      readonly List<(ITessagingSqlLayer.HeldTevent Tevent, Outcome Outcome)> _tevents = [];

      internal HeldTeventResolution(KnownPeer peer) => _peer = peer;

      internal int Count => _tevents.Count;

      internal void Add(ITessagingSqlLayer.HeldTevent tevent, Outcome outcome) => _tevents.Add((tevent, outcome));

      internal IReadOnlyList<TessageId> GetTessageIds() => [.._tevents.Select(it => it.Tevent.TessageId)];

      internal IReadOnlyList<TessageId> GetTessageIds(Outcome outcome) => [.._tevents.Where(it => it.Outcome == outcome).Select(it => it.Tevent.TessageId)];

      ///<summary>Those of <paramref name="rows"/> that the peer is to get: all but the ones that this strands or deletes.</summary>
      internal IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage> GetRowsToDeliver(IReadOnlyList<ITessagingSqlLayer.UnnumberedTessage> rows)
      {
         var removed = _tevents.Where(it => it.Outcome != Outcome.Bound).Select(it => it.Tevent.TessageId).ToHashSet();
         return [..rows.Where(it => !removed.Contains(it.TessageId))];
      }

      ///<summary>Logs one line for all of <paramref name="resolutions"/>, and a warning for what they stranded. Called once they have committed.</summary>
      internal static void Log(IReadOnlyCollection<HeldTeventResolution> resolutions)
      {
         foreach(var ofPeer in resolutions.GroupBy(it => it._peer.Id, it => it._tevents))
         {
            var tevents = ofPeer.SelectMany(it => it).ToList();
            if(tevents.Count == 0) continue;
            var stranded = tevents.Where(it => it.Outcome == Outcome.Stranded).ToList();
            typeof(HeldTeventResolution).Log().Info($"Of {tevents.Count} tevent(s) held for the required peer {ofPeer.Key} until it advertised its subscriptions, {CountOf(Outcome.Bound)} match them and are delivered in order, and {CountOf(Outcome.Deleted)} that it doesn't subscribe to are deleted.");
            if(stranded.Count > 0)
               typeof(HeldTeventResolution).Log().Warning($"The peer {ofPeer.Key} subscribes to {stranded.Count} tevent(s) that were held for it by what their types were when they were published, but no longer by what they are in this build. They are stranded: stored, visible, and not delivered, awaiting explicit resolution. Types: {string.Join(", ", stranded.Select(it => it.Tevent.TypeId.Type.FullName).Distinct())}.");

            int CountOf(Outcome outcome) => tevents.Count(it => it.Outcome == outcome);
         }
      }
   }
}
