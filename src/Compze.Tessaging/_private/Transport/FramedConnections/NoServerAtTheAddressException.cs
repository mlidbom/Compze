using Compze.Tessaging.Endpoints.Discovery;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>What an <see cref="IConnectionOpener"/> throws when it finds that no server is at the<br/>
/// <see cref="EndpointAddress"/> it was to open a connection to. Another attempt right away would find the same, so a<br/>
/// <see cref="ClientConnection"/> that ended in this is not replaced (<see cref="ClientConnection.CanReconnect"/>).</summary>
sealed class NoServerAtTheAddressException : IOException
{
   internal NoServerAtTheAddressException(string message, Exception? cause = null) : base(message, cause) {}
}
