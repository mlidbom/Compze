namespace Compze.Tessaging.Typermedia;

///<summary>The receiver rejected the request before execution or the caller established that it never sent it. Repeating this attempt cannot duplicate its handler's work.</summary>
///<remarks>When the receiver speaks another version of Compze's transport protocol than this process does, its<br/>
/// <see cref="Exception.InnerException"/> is an <see cref="EndpointSpeaksAnotherProtocolVersionException"/>, which says how a<br/>
/// process that launches the receiver recovers.</remarks>
public class TessageNotExecutedException : Exception
{
   internal TessageNotExecutedException(string details, Exception? cause = null) : base(details, cause) {}
}
