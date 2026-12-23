using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.TessageBus.Exceptions;

///<summary>Thrown when a tommand is sent whose type nothing known handles: neither this endpoint's own handlers nor any<br/>
/// known peer's advertisement (see <see cref="IPeerRegistry"/>). A tommand binds to a specific receiver at send<br/>
/// time, and an endpoint handling the type must have been discovered at least once to be bound to — first contact is the boundary<br/>
/// (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>). The send first waits for that first contact, up to the endpoint's<br/>
/// handler-availability timeout (see <c>IHandlerAvailability</c>), and throws this once the timeout has expired. It throws this at once<br/>
/// when the endpoint is stopping, as when one of its handlers sends the tommand meanwhile: the endpoint then discovers no other<br/>
/// endpoint any more. Public because it reaches the sending application code, which must be able to catch it.</summary>
///<remarks>To stop an endpoint whose handlers send tommands, let it discover the endpoints that handle them first:<br/>
/// <see cref="IEndpoint.AwaitReadinessAsync"/> waits for that.</remarks>
public class NoHandlerForTessageTypeException : Exception
{
   NoHandlerForTessageTypeException(string message) : base(message) {}

   internal static NoHandlerForTessageTypeException Create(Type tommandType, HandlerWaitEndReason waitEndReason) => new(
      $"Nothing handles the tommand type {tommandType.GetFullNameCompilable()}: neither this endpoint's own handlers nor any known peer's advertisement. {waitEndReason.Description} "
      + "An endpoint that handles the type must be discovered at least once before sends can bind to it. If none ever is, that is almost certainly a deployment or configuration error: the handling endpoint is not deployed, does not announce to this endpoint's registry, or does not advertise the type.");
}
