using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   ///<summary>What one round of <see cref="ITessageStorage.NumberCommittedTessagesAsync"/> did.</summary>
   internal sealed class NumberingRoundResult(IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)> numberedTessages, bool hasUnnumberedTessages)
   {
      ///<summary>Each tessage the round numbered, in wire format, with its receiver.</summary>
      internal IReadOnlyList<(EndpointId ReceiverId, TransportTessage.Outgoing Tessage)> NumberedTessages { get; } = numberedTessages;

      ///<summary>Whether the round reached its limit, and left committed tessages for the next round.</summary>
      internal bool HasUnnumberedTessages { get; } = hasUnnumberedTessages;
   }
}
