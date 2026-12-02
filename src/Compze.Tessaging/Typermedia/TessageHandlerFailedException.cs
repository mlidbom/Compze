namespace Compze.Tessaging.Typermedia;

///<summary>The serving endpoint's handler failed or its result could not be encoded. The message identifies the cause.<br/>
/// A tommand may already have committed when its result cannot be encoded.</summary>
public sealed class TessageHandlerFailedException : Exception
{
   internal TessageHandlerFailedException(string details, Exception? cause = null) : base(details, cause) {}
}
