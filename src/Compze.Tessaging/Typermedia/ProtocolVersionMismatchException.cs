using Compze.Tessaging.Typermedia.Client;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.Typermedia;

///<summary>The endpoint a call was for speaks another version of Compze's transport protocol than this process does, so the<br/>
/// two cannot converse: their processes run Compze packages that speak different versions. The call was never sent, so a<br/>
/// caller gets it as the <see cref="Exception.InnerException"/> of a <see cref="TessageNotExecutedException"/>.</summary>
///<remarks>A process that launches the endpoint it calls can recover: catch the <see cref="TessageNotExecutedException"/><br/>
/// whose <see cref="Exception.InnerException"/> is this exception, replace the endpoint's process with one that runs the same<br/>
/// Compze packages as this one, and call it again. Otherwise it is for whoever deploys the two: its message names both<br/>
/// versions, and says to upgrade the one that speaks the older.</remarks>
///<remarks>A call that an endpoint's navigator routes by its type, among the endpoints it discovers through its registry, never<br/>
/// reaches an endpoint of another version: the navigator cannot ask such an endpoint what it serves. When only such an<br/>
/// endpoint could serve the type, the call ends in a <see cref="NoHandlerForTypermediaTypeException"/>, whose message names<br/>
/// that endpoint.</remarks>
public sealed class ProtocolVersionMismatchException : Exception
{
   internal ProtocolVersionMismatchException(int localProtocolVersion, int endpointProtocolVersion)
      : base($"The endpoint speaks version {endpointProtocolVersion} of Compze's transport protocol and this process speaks version {localProtocolVersion}, so they cannot converse. {ProtocolVersionDifference.GetUpgradeGuidance(localProtocolVersion, peerProtocolVersion: endpointProtocolVersion, peerProcessDescription: EndpointProcessDescription)}")
   {
      LocalProtocolVersion = localProtocolVersion;
      EndpointProtocolVersion = endpointProtocolVersion;
   }

   const string EndpointProcessDescription = "the endpoint's process";

   ///<summary>The version of Compze's transport protocol that this process speaks.</summary>
   public int LocalProtocolVersion { get; }

   ///<summary>The version of Compze's transport protocol that the endpoint speaks.</summary>
   public int EndpointProtocolVersion { get; }

   ///<summary>Says which of the two processes to upgrade: the one that speaks the older version.</summary>
   internal string UpgradeGuidance => ProtocolVersionDifference.GetUpgradeGuidance(LocalProtocolVersion, peerProtocolVersion: EndpointProtocolVersion, peerProcessDescription: EndpointProcessDescription);
}
