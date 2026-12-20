namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>What a read or a write on a <see cref="ServerConnectionStream"/> fails with once the server itself has closed the<br/>
/// connection: the end of the connection, which the server chose, and no failure. Its <see cref="Exception.InnerException"/> is<br/>
/// what the transport's stream threw.</summary>
sealed class ServerClosedConnectionException : IOException
{
   internal ServerClosedConnectionException(Exception streamException) : base("The server had closed the connection.", streamException) {}
}
