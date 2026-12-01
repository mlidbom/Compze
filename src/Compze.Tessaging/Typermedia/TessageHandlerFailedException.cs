namespace Compze.Tessaging.Typermedia;

///<summary>The serving endpoint's handler failed. Its exception type and details are included in the message.</summary>
public sealed class TessageHandlerFailedException : Exception
{
   internal TessageHandlerFailedException(string details, Exception? cause = null) : base(details, cause) {}
}
