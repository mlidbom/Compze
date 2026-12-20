using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>Upgrade guidance shared by <see cref="ProtocolVersionMismatchException"/> and the endpoint log<br/>
/// when a client and server use incompatible transport protocol versions.</summary>
static class ProtocolVersionDifference
{
   ///<summary>Says which of the two processes to upgrade: the one that speaks the older version.<br/>
   /// <paramref name="peerProcessDescription"/> is what to call the other one, such as "the endpoint's process".</summary>
   internal static string GetUpgradeGuidance(int localProtocolVersion, int peerProtocolVersion, string peerProcessDescription) =>
      $"Upgrade the Compze packages of {(localProtocolVersion < peerProtocolVersion ? "this process" : peerProcessDescription)}, which speaks the older version.";
}
