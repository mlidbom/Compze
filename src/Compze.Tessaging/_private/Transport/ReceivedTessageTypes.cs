using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._private.Transport;

///<summary>Asserts that this endpoint maps the type of each tevent and tommand that arrives for its handlers, and stops the<br/>
/// endpoint on one it doesn't map: a fatal failure (<see cref="FatalFailures"/>).</summary>
///<remarks>A tessage arrives only where its sender routed it, and the sender routes by this endpoint's advertisement, which<br/>
/// lists only types this endpoint maps. So the one tessage that can arrive with a type this endpoint doesn't map is a tevent<br/>
/// whose type is new in a newer version of its contract assembly than this endpoint runs, and which matches one of this<br/>
/// endpoint's subscriptions through a supertype that this endpoint's version has. This endpoint can't handle it, and must not<br/>
/// skip it, so it stops. An exactly-once tevent waits in the publisher's outbox, in its place, until this endpoint runs a<br/>
/// version of the assembly that has the type.</remarks>
class ReceivedTessageTypes
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<ReceivedTessageTypes>()
                                  .CreatedBy((ITypeMap typeMap, FatalFailures fatalFailures, EndpointConfiguration configuration) => new ReceivedTessageTypes(typeMap, fatalFailures, configuration)));

   readonly ITypeMap _typeMap;
   readonly FatalFailures _fatalFailures;
   readonly EndpointConfiguration _configuration;

   ReceivedTessageTypes(ITypeMap typeMap, FatalFailures fatalFailures, EndpointConfiguration configuration)
   {
      _typeMap = typeMap;
      _fatalFailures = fatalFailures;
      _configuration = configuration;
   }

   ///<summary>Throws, and stops this endpoint, unless this endpoint maps the type of the tessage <paramref name="request"/> carries.</summary>
   internal void AssertThisEndpointMapsTheTypeOf(TransportRequest request)
   {
      if(_typeMap.TryGetId(request.PayloadTypeIdString, out _)) return;

      var failure = new InvalidOperationException(UnmappedMessage(request));
      _fatalFailures.Report(failure);
      throw failure;
   }

   string UnmappedMessage(TransportRequest request) =>
      $"The endpoint {_configuration.Name} received a tessage ({request.Kind}) of the type {request.PayloadTypeName}, type id {request.PayloadTypeIdString}, which it has no type mapping for, so it stops. "
    + "A tessage arrives only where this endpoint's advertisement routes it, which lists only types this endpoint maps, so it is a tevent whose type is new in a newer version of its contract assembly than this endpoint runs, matching one of this endpoint's subscriptions through a supertype. "
    + "Only the endpoint that owns a contract assembly may run a newer version of it, and the endpoints subscribing through a supertype must be upgraded before it publishes a new tevent type. "
    + (request.Kind == TransportRequestKind.ExactlyOnceTevent
          ? "Upgrade this endpoint to that version of the contract assembly and start it again: the tevent waits in the publisher's outbox until then."
          : "Upgrade this endpoint to that version of the contract assembly and start it again. Best-effort tevents published to it meanwhile, this one included, may be lost, as best-effort delivery allows.");
}
