using Compze.Tessaging.Hosting.Testing._private;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>How an <see cref="IEndpointThatFailsItsConnections"/> fails each connection a client opens to it: one of the ways<br/>
/// a real endpoint's connections fail, chosen by a test that specifies what its client does then.</summary>
///<remarks>Each way is a type of its own, so adding a way changes neither the endpoint nor the other ways. Compze defines<br/>
/// them, not its consumers: a way works on the connection itself, which belongs to Compze's transport.</remarks>
public abstract class ConnectionFailure
{
   private protected ConnectionFailure() {}

   ///<summary>Breaks each connection as soon as the client has opened it, before the client could send anything over it:<br/>
   /// as a connection to an endpoint breaks when the endpoint's process ends. The client knows that nothing it asked for<br/>
   /// was done.</summary>
   public static ConnectionFailure BreakEachConnection { get; } = new BreakingEachConnection();

   ///<summary>Fails <paramref name="connection"/>, which a client just opened, and completes when done with it. The endpoint<br/>
   /// then closes the connection, if this hasn't.</summary>
   ///<param name="connection">The connection, as the transport accepted it.</param>
   ///<param name="endpointStopping">Cancelled as the endpoint is disposed: a way that keeps a connection open lets go of it<br/>
   /// then.</param>
   internal abstract Task FailAsync(Stream connection, CancellationToken endpointStopping);
}
