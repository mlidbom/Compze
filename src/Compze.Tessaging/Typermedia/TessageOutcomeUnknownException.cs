namespace Compze.Tessaging.Typermedia;

///<summary>The receiver could have executed the request. Repeating a post could repeat committed work.</summary>
public sealed class TessageOutcomeUnknownException : Exception
{
   internal TessageOutcomeUnknownException(string details, Exception? cause = null) : base(details, cause) {}
}
