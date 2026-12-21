using Compze.Tessaging.Endpoints;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging._private.Routing;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia.Client;

///<summary>Thrown when a typermedia tessage's type has no handler anywhere the sender can reach. For an endpoint navigating<br/>
/// remote typermedia this is exclusively the failure of an expired handler-availability timeout: the send first waited, bounded, for a route to appear<br/>
/// (see <c>IHandlerAvailability</c>), and the message distinguishes known-but-down — a known peer serves the type and is down —<br/>
/// from never-seen: nothing this endpoint has ever discovered serves it, almost certainly a deployment or configuration error. It<br/>
/// also names each registered endpoint that this endpoint could not ask what it serves, because the two speak different<br/>
/// versions of the transport protocol: the handler may be one of theirs. An<br/>
/// external client application's router throws it immediately instead: the client connects explicitly to every endpoint it<br/>
/// navigates, so there is no discovery to wait for. For an <see cref="IEndpointAddressedTypermediaTessage"/> only a handler in the<br/>
/// endpoint it is addressed to counts, and the message names that endpoint. Public because it reaches client code, which must be able to catch it.</summary>
public class NoHandlerForTypermediaTypeException : TessageNotExecutedException
{
   NoHandlerForTypermediaTypeException(string message) : base(message) {}

   internal static NoHandlerForTypermediaTypeException FromHandlerAvailabilityTimeout(Type tessageType, TimeSpan timeout, IReadOnlyList<EndpointId> knownHandlerEndpointIds, IReadOnlyList<ProtocolIncompatibleEndpoint> incompatibleEndpoints) => new(
      $"No connected endpoint advertises a handler for the typermedia type {tessageType.GetFullNameCompilable()}, and none appeared within the endpoint's handler-availability timeout (waited {timeout.TotalSeconds:0.###}s). "
      + (knownHandlerEndpointIds.Count == 0
            ? "Nothing this endpoint has ever discovered serves the type: almost certainly a deployment or configuration error — the endpoint serving it is not deployed, does not announce to this endpoint's registry, or does not advertise the type."
            : $"Known peers whose last-known advertisement serves it: {string.Join(", ", knownHandlerEndpointIds)} — the handler peer is known and currently down, and did not return in time.")
      + DescribeIncompatibleEndpoints(incompatibleEndpoints));

   internal static NoHandlerForTypermediaTypeException FromConnectedAddressedEndpointWithoutHandler(Type tessageType, EndpointId endpoint, TimeSpan timeout) => new(
      $"The typermedia tessage of type {tessageType.GetFullNameCompilable()} is addressed to endpoint {endpoint}, which is connected but advertises no handler for the type, and did not start advertising one within the sending endpoint's handler-availability timeout (waited {timeout.TotalSeconds:0.###}s). "
      + "Either the tessage was created with the id of the wrong endpoint, or that endpoint runs a version that does not handle the type.");

   internal static NoHandlerForTypermediaTypeException FromDisconnectedAddressedEndpoint(Type tessageType, EndpointId endpoint, TimeSpan timeout, bool isKnownHandler, IReadOnlyList<ProtocolIncompatibleEndpoint> incompatibleEndpoints) => new(
      $"The typermedia tessage of type {tessageType.GetFullNameCompilable()} is addressed to endpoint {endpoint}, which is not connected and did not connect within the sending endpoint's handler-availability timeout (waited {timeout.TotalSeconds:0.###}s). "
      + (isKnownHandler
            ? "It is a known peer whose last-known advertisement serves the type: it is currently down, and did not return in time."
            : "This endpoint has never discovered it serving the type: it is not running, does not announce to this endpoint's registry, or the tessage was created with the id of the wrong endpoint.")
      + DescribeIncompatibleEndpoints(incompatibleEndpoints));

   ///<summary>For a tessage addressed to the sending endpoint itself: its handlers are fixed when it is built, so there is nothing to wait for.</summary>
   internal static NoHandlerForTypermediaTypeException FromSendingEndpointWithoutHandler(Type tessageType, EndpointId endpoint) => new(
      $"The typermedia tessage of type {tessageType.GetFullNameCompilable()} is addressed to endpoint {endpoint}, the endpoint that sent it, which has no handler for the type.");

   internal static NoHandlerForTypermediaTypeException FromClientConnections(Type tessageType) => new(
      $"No connected endpoint advertises a handler for the typermedia type {tessageType.GetFullNameCompilable()}. An external client application connects explicitly to every endpoint it navigates: connect to the endpoint serving this type before navigating it.");

   internal static NoHandlerForTypermediaTypeException FromClientWithoutConnectionToAddressedEndpoint(Type tessageType, EndpointId endpoint) => new(
      $"The typermedia tessage of type {tessageType.GetFullNameCompilable()} is addressed to endpoint {endpoint}, and none of the endpoints this client is connected to is that endpoint and advertises a handler for the type. An external client application connects explicitly to every endpoint it navigates: connect to that endpoint before navigating it.");

   static string DescribeIncompatibleEndpoints(IReadOnlyList<ProtocolIncompatibleEndpoint> incompatibleEndpoints) =>
      incompatibleEndpoints.Count == 0
         ? ""
         : $" This endpoint could not retrieve advertisements from these registered endpoints, one of which may have the handler: {string.Join(" ", incompatibleEndpoints.Select(it => it.Description))}";
}
