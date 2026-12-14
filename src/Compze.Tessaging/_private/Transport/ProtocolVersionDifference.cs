using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>What whoever deploys two processes is told when the two speak different versions of Compze's transport protocol,<br/>
/// by the client that finds it out (<see cref="EndpointSpeaksAnotherProtocolVersionException"/>) and in the log of the<br/>
/// endpoint that refuses such a client.</summary>
static class ProtocolVersionDifference
{
   ///<summary>Says which of the two processes to upgrade: the one that speaks the older version.<br/>
   /// <paramref name="thePeersProcess"/> is what to call the other one, such as "the endpoint's process".</summary>
   internal static string WhichToUpgrade(int thisProcessSpeaks, int thePeerSpeaks, string thePeersProcess) =>
      $"Upgrade the Compze packages of {(thisProcessSpeaks < thePeerSpeaks ? "this process" : thePeersProcess)}, which speaks the older version.";
}
