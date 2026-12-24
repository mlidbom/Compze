using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   ///<summary>What one round of <see cref="ITessageStorage.NumberCommittedTessagesAsync"/> did.</summary>
   internal sealed class NumberingRoundResult
   {
      ///<summary>Of a round that found no unnumbered tessage.</summary>
      internal static readonly NumberingRoundResult Nothing = new([], new HashSet<EndpointId>(), hasUnnumberedTessages: false);

      internal NumberingRoundResult(IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)> numberedTessages, IReadOnlySet<EndpointId> unadvertisedReceiverIds, bool hasUnnumberedTessages)
      {
         NumberedTessages = numberedTessages;
         DeliverableTessages = [..numberedTessages.Where(it => !unadvertisedReceiverIds.Contains(it.ReceiverId))];
         HasUnnumberedTessages = hasUnnumberedTessages;
      }

      ///<summary>Each tessage the round numbered, in wire format, with its receiver.</summary>
      internal IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)> NumberedTessages { get; }

      ///<summary>Those of <see cref="NumberedTessages"/> to pass to the receiver's live delivery stream. The rest are to peers that hadn't<br/>
      /// advertised when the round looked, and may be held for them.</summary>
      ///<remarks>Such a peer may have advertised, and its stream started, by the time the round's result is used. What was held for it has<br/>
      /// then been resolved, and the rest is in the backlog that the stream loads, since the round committed first.</remarks>
      internal IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)> DeliverableTessages { get; }

      ///<summary>Whether the round reached its limit, and left committed tessages for the next round.</summary>
      internal bool HasUnnumberedTessages { get; }
   }
}
