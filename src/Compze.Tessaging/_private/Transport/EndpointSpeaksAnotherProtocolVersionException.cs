using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>A transport client found that the endpoint it was to converse with speaks another version of Compze's transport<br/>
/// protocol than its own process does. No exchange between the two can work until both run Compze packages that speak the<br/>
/// same version, so the exchange fails at once, and is not tried again.</summary>
///<remarks>It is a mistake in what was deployed, which no code can recover from, and its message is for whoever deploys:<br/>
/// it names both versions and says which of the two processes to upgrade. A caller receives it as the cause of a<br/>
/// <see cref="TessageNotExecutedException"/>.</remarks>
///<remarks>How a client finds it out is the transport's own: from the name of a pipe, from the preface an endpoint answers<br/>
/// a connection with, or from the answer to an HTTP request.</remarks>
sealed class EndpointSpeaksAnotherProtocolVersionException : Exception
{
   internal EndpointSpeaksAnotherProtocolVersionException(int thisProcessSpeaks, int theEndpointSpeaks)
      : base($"The endpoint speaks version {theEndpointSpeaks} of Compze's transport protocol and this process speaks version {thisProcessSpeaks}, so they cannot converse. {ProtocolVersionDifference.WhichToUpgrade(thisProcessSpeaks, thePeerSpeaks: theEndpointSpeaks, thePeersProcess: TheEndpointsProcess)}")
   {
      ThisProcessSpeaks = thisProcessSpeaks;
      TheEndpointSpeaks = theEndpointSpeaks;
   }

   const string TheEndpointsProcess = "the endpoint's process";

   internal int ThisProcessSpeaks { get; }
   internal int TheEndpointSpeaks { get; }

   ///<summary>Says which of the two processes to upgrade: the one that speaks the older version.</summary>
   internal string WhichToUpgrade => ProtocolVersionDifference.WhichToUpgrade(ThisProcessSpeaks, thePeerSpeaks: TheEndpointSpeaks, thePeersProcess: TheEndpointsProcess);
}
