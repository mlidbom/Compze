using Compze.Tessaging.Typermedia.Client;

namespace Compze.Tessaging.Typermedia;

///<summary>The receiver could have executed the request. Repeating a post could repeat committed work.</summary>
///<remarks>When a tuery's connection is lost, the endpoint that sent it has already tried to ask it once more before it throws this,<br/>
/// unless that endpoint is stopping. If no process of the receiving endpoint could be reached in time, the<br/>
/// <see cref="Exception.InnerException"/> is the <see cref="NoHandlerForTypermediaTypeException"/> that says so. A tommand is never sent<br/>
/// again, and a <see cref="TypermediaClient"/> asks nothing again.</remarks>
public sealed class TessageOutcomeUnknownException : Exception
{
   internal TessageOutcomeUnknownException(string details, Exception? cause = null) : base(details, cause) {}
}
