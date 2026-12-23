using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus._private.TessageHandling.Dispatching;

///<summary>The handler availability timeout elapsed, or the endpoint was stopping, with multiple known peers advertising the<br/>
/// tommand type and none connected. A handler replacement can leave an earlier peer in the registry. Binding to a specific receiver<br/>
/// at send time preserves exactly-once delivery in order. With no connected handler, the sender cannot<br/>
/// determine which advertisement is current. See <c>src/Compze.Tessaging/dev_docs/peers.md</c>.</summary>
class MultipleHandlersForTessageTypeException : Exception
{
   MultipleHandlersForTessageTypeException(string message) : base(message) {}

   internal static MultipleHandlersForTessageTypeException Create(Type tommandType, IReadOnlyList<EndpointId> knownHandlerIds, HandlerWaitEndReason waitEndReason) => new(
      $"More than one known peer advertises handling the tommand type {tommandType.GetFullNameCompilable()} ({string.Join(", ", knownHandlerIds)}), and none of them is live. {waitEndReason.Description} "
      + "A tommand binds to one specific receiver at send time, and with several known handlers there is no way to know which is current. This happens after a handler replacement whose retired endpoint is still known: bring the current handler up, so the send binds to the live one.");
}
