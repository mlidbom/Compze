using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Routing;

///<summary>A registered endpoint whose transport protocol version prevents discovery of its handlers.</summary>
sealed class ProtocolIncompatibleEndpoint
{
   readonly EndpointAddress _address;
   readonly ProtocolVersionMismatchException _versionMismatch;

   internal ProtocolIncompatibleEndpoint(EndpointAddress address, ProtocolVersionMismatchException versionMismatch)
   {
      _address = address;
      _versionMismatch = versionMismatch;
   }

   ///<summary>For whoever deploys: where the endpoint listens, which version it and this process speak, and which of the<br/>
   /// two processes to upgrade.</summary>
   internal string Description =>
      $"The endpoint at {_address.Uri} speaks version {_versionMismatch.EndpointProtocolVersion} of Compze's transport protocol and this process speaks version {_versionMismatch.LocalProtocolVersion}. {_versionMismatch.UpgradeGuidance}";
}
