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
      internal static readonly NumberingRoundResult Nothing = new([], new HashSet<(EndpointId, TessageId)>(), hasUnnumberedTessages: false);

      ///<param name="numberedTessages">Each tessage the round numbered, with its receiver.</param>
      ///<param name="heldTevents">Those of them that are held for their receiver.</param>
      ///<param name="hasUnnumberedTessages">Whether the round left committed tessages for the next.</param>
      internal NumberingRoundResult(IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)> numberedTessages, IReadOnlySet<(EndpointId ReceiverId, TessageId TessageId)> heldTevents, bool hasUnnumberedTessages)
      {
         NumberedTessages = numberedTessages;
         DeliverableTessages = [..numberedTessages.Where(it => !heldTevents.Contains((it.ReceiverId, it.Tessage.TessageId)))];
         HasUnnumberedTessages = hasUnnumberedTessages;
      }

      ///<summary>Each tessage the round numbered, in wire format, with its receiver.</summary>
      internal IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)> NumberedTessages { get; }

      ///<summary>Those of <see cref="NumberedTessages"/> to pass to the receiver's live delivery stream, if it has one: all but the held<br/>
      /// tevents.</summary>
      ///<remarks>The receiver of a held tevent may have advertised, and its stream started, by the time the round's result is used. The tevent<br/>
      /// has then been bound or deleted. If it was bound, it is in the backlog that the stream loads: its mark made the resolution wait for<br/>
      /// the round's commit. Nothing makes a stream wait for a round that numbered only bound tessages for its receiver, and its backlog<br/>
      /// may have been loaded before they had numbers. So the round must pass on every one of them.</remarks>
      internal IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)> DeliverableTessages { get; }

      ///<summary>Whether the round reached its limit, and left committed tessages for the next round.</summary>
      internal bool HasUnnumberedTessages { get; }
   }
}
