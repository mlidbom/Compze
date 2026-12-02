namespace Compze.Tessaging.Typermedia;

///<summary>The receiver refused the request before execution or the caller established that it never sent it. Repeating this attempt cannot duplicate its handler's work.</summary>
public class TessageNotExecutedException : Exception
{
   internal TessageNotExecutedException(string details, Exception? cause = null) : base(details, cause) {}
}
