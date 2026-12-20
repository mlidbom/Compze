using Compze.Tessaging.Endpoints;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging._private.Routing;

namespace Compze.Tessaging.Typermedia.Client;

///<summary>Thrown when a typermedia tessage's type has no handler anywhere the sender can reach. For an endpoint navigating<br/>
/// remote typermedia this is exclusively the failure of an expired handler-availability timeout: the send first waited, bounded, for a route to appear<br/>
/// (see <c>IHandlerAvailability</c>), and the message distinguishes known-but-down — a known peer serves the type and is down —<br/>
/// from never-seen: nothing this endpoint has ever discovered serves it, almost certainly a deployment or configuration error. It<br/>
/// also names each registered endpoint that this endpoint could not ask what it serves, because the two speak different<br/>
/// versions of the transport protocol: the handler may be one of theirs. An<br/>
/// external client application's router throws it immediately instead: the client connects explicitly to every endpoint it<br/>
/// navigates, so there is no discovery to wait for. Public because it reaches client code, which must be able to catch it.</summary>
public class NoHandlerForTypermediaTypeException : TessageNotExecutedException
{
   NoHandlerForTypermediaTypeException(string message) : base(message) {}

   internal static NoHandlerForTypermediaTypeException FromHandlerAvailabilityTimeout(Type tessageType, TimeSpan timeout, IReadOnlyList<EndpointId> knownHandlerEndpointIds, IReadOnlyList<RegisteredEndpointOfAnotherProtocolVersion> incompatibleEndpoints) => new(
      $"No connected endpoint advertises a handler for the typermedia type {tessageType.GetFullNameCompilable()}, and none appeared within the endpoint's handler-availability timeout (waited {timeout.TotalSeconds:0.###}s). "
      + (knownHandlerEndpointIds.Count == 0
            ? "Nothing this endpoint has ever discovered serves the type: almost certainly a deployment or configuration error — the endpoint serving it is not deployed, does not announce to this endpoint's registry, or does not advertise the type."
            : $"Known peers whose last-known advertisement serves it: {string.Join(", ", knownHandlerEndpointIds)} — the handler peer is known and currently down, and did not return in time.")
      + (incompatibleEndpoints.Count == 0
            ? ""
            : $" This endpoint could not retrieve advertisements from these registered endpoints, one of which may have the handler: {string.Join(" ", incompatibleEndpoints.Select(it => it.Description))}"));

   internal static NoHandlerForTypermediaTypeException FromClientConnections(Type tessageType) => new(
      $"No connected endpoint advertises a handler for the typermedia type {tessageType.GetFullNameCompilable()}. An external client application connects explicitly to every endpoint it navigates: connect to the endpoint serving this type before navigating it.");
}
