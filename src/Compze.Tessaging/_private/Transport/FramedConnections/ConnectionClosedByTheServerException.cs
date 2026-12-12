namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>What a read or a write on a <see cref="ServerEndOfAConnection"/> fails with once the server itself has closed the<br/>
/// connection: the end of the connection, which the server chose, and no failure. Its <see cref="Exception.InnerException"/> is<br/>
/// what the transport's stream threw.</summary>
sealed class ConnectionClosedByTheServerException : IOException
{
   internal ConnectionClosedByTheServerException(Exception whatTheStreamThrew) : base("The server had closed the connection.", whatTheStreamThrew) {}
}
