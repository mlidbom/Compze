using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>What an <see cref="IConnectionOpener"/> throws when it finds that no server is at the<br/>
/// <see cref="EndpointAddress"/> it was to open a connection to. A server gets a fresh address each time it starts, so<br/>
/// another attempt at the same address would find the same: a <see cref="ClientConnection"/> that ended in this is not<br/>
/// replaced (<see cref="ClientConnection.CanReconnect"/>).</summary>
sealed class NoServerAtTheAddressException : IOException
{
   internal NoServerAtTheAddressException(string message, Exception? cause = null) : base(message, cause) {}
}
