namespace Compze.Tessaging.Typermedia;

///<summary>The endpoint rejected the call because it was stopping. It certainly wasn't executed, so the caller can make it again to the<br/>
/// endpoint's successor, its next process.</summary>
///<remarks>A <see cref="Client.TypermediaClient"/> gets this, since it waits for nothing. A call from one endpoint to another waits for the next<br/>
/// process by itself, within the calling endpoint's handler-availability timeout. It gets this only when the calling endpoint is<br/>
/// stopping too, as does a call to a type that the calling endpoint serves itself.</remarks>
public sealed class EndpointStoppingBeforeExecutionException : TessageNotExecutedException
{
   internal EndpointStoppingBeforeExecutionException(string details, Exception? cause = null) : base(details, cause) {}
}
