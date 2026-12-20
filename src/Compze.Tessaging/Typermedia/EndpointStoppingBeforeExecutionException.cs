namespace Compze.Tessaging.Typermedia;

///<summary>The endpoint rejected this attempt before execution because it was stopping. The caller can post to its successor.</summary>
public sealed class EndpointStoppingBeforeExecutionException : TessageNotExecutedException
{
   internal EndpointStoppingBeforeExecutionException(string details, Exception? cause = null) : base(details, cause) {}
}
