using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging._private.Routing;

///<summary>An endpoint that the registry lists and the router passed over: it speaks another version of Compze's transport<br/>
/// protocol than this process does, so the router could not ask it what it serves. A failure that such an endpoint may<br/>
/// be behind, as a wait for a handler that never appeared, names it.</summary>
sealed class RegisteredEndpointOfAnotherProtocolVersion
{
   readonly EndpointAddress _address;
   readonly EndpointSpeaksAnotherProtocolVersionException _whatTheTransportFound;

   internal RegisteredEndpointOfAnotherProtocolVersion(EndpointAddress address, EndpointSpeaksAnotherProtocolVersionException whatTheTransportFound)
   {
      _address = address;
      _whatTheTransportFound = whatTheTransportFound;
   }

   ///<summary>For whoever deploys: where the endpoint listens, which version it and this process speak, and which of the<br/>
   /// two processes to upgrade.</summary>
   internal string Description =>
      $"The endpoint at {_address.Uri} speaks version {_whatTheTransportFound.TheEndpointSpeaks} of Compze's transport protocol and this process speaks version {_whatTheTransportFound.ThisProcessSpeaks}. {_whatTheTransportFound.WhichToUpgrade}";
}
