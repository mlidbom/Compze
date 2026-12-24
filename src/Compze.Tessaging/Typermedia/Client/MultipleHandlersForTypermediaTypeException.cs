using Compze.Tessaging._private.HandlerAvailability;
using Compze.Tessaging.Endpoints;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia.Client;

///<summary>Thrown when a typermedia tessage is executed while more than one connected endpoint advertises handling its type.<br/>
/// A typermedia tessage executes on exactly one handler, and with several live handlers there is no way to know which is<br/>
/// intended, so the send fails loud naming the endpoints — never a crash of the topology machinery and never a silent pick.<br/>
/// For an endpoint navigating remote typermedia, the send first waits for the ambiguity to resolve, up to the endpoint's<br/>
/// handler-availability timeout: a rolling replacement resolves it the moment the retiring endpoint retracts. It throws this once the<br/>
/// timeout has expired, or at once when the endpoint is stopping, since it then doesn't wait for the ambiguity to resolve. An<br/>
/// external client application's router throws it immediately instead: the client's connections change only by its own<br/>
/// explicit connects, so there is nothing to wait for. An <see cref="IEndpointAddressedTypermediaTessage"/> never causes it:<br/>
/// it names the endpoint it goes to.</summary>
public class MultipleHandlersForTypermediaTypeException : TessageNotExecutedException
{
   //review: This exception is public, while its TessageBus counterpart,
   //   Dispatching.MultipleHandlersForTessageTypeException, is
   //   internal on purpose: a configuration bug isn't recoverable. Decide whether a caller can recover from this one (a rolling
   //   replacement may resolve the ambiguity, so a retry may succeed), and either make it internal too or say here why the two
   //   differ. (website-and-docs, 2026-11-24)

   MultipleHandlersForTypermediaTypeException(string message) : base(message) {}

   internal static MultipleHandlersForTypermediaTypeException FromAmbiguousRoutes(Type tessageType, IReadOnlyList<EndpointId> handlerEndpointIds, HandlerWaitEndReason waitEndReason) => new(
      $"More than one connected endpoint advertises handling the typermedia type {tessageType.GetFullNameCompilable()} ({string.Join(", ", handlerEndpointIds)}). {waitEndReason.Description} "
      + "A typermedia tessage executes on exactly one handler, and with several live handlers there is no way to know which is intended. " + Remedies);

   internal static MultipleHandlersForTypermediaTypeException FromClientConnections(Type tessageType, IReadOnlyList<EndpointId> handlerEndpointIds) => new(
      $"More than one connected endpoint advertises handling the typermedia type {tessageType.GetFullNameCompilable()} ({string.Join(", ", handlerEndpointIds)}). A typermedia tessage executes on exactly one handler, and with several live handlers there is no way to know which is intended. " + Remedies);

   const string Remedies = "This happens when a replacement endpoint runs alongside the endpoint it replaces: retire one of them. "
                         + $"If several endpoints are meant to serve the type, make it an {nameof(IEndpointAddressedTypermediaTessage)}, so that each tessage names the endpoint it goes to.";
}
