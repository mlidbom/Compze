namespace Compze.Tessaging._private.Transport;

///<summary>A client instance's presence at this endpoint's transport server: from when the server accepts the instance's<br/>
/// first connection until its last connection has closed and the server has finished executing what it read from them.<br/>
/// A client instance is one endpoint instance's transport client, so once its presence has ended, nothing more can reach<br/>
/// this endpoint from that endpoint instance over the connections it had.</summary>
///<remarks>A client instance that connects again after its presence ended has a new presence.</remarks>
interface IClientInstancePresence
{
   ///<summary>Completes when the presence ends.</summary>
   Task Ended { get; }
}
