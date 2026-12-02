namespace Compze.Tessaging.Typermedia;

///<summary>The serving endpoint's handler failed or its result could not be prepared. The message identifies the cause.<br/>
/// A tommand's unit of work rolled back. Effects outside its transaction may remain.</summary>
public sealed class TessageHandlerFailedException : Exception
{
   internal TessageHandlerFailedException(string details, Exception? cause = null) : base(details, cause) {}
}
