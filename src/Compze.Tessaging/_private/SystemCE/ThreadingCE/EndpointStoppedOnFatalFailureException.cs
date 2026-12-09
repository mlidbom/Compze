using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.SystemCE.ThreadingCE;

///<summary>The fatal failures an endpoint reports through <see cref="IEndpoint.Stopped"/> or after cleanup.<br/>
/// A report while work is still running includes the final-join timeout and the endpoint's process-lock status.</summary>
class EndpointStoppedOnFatalFailureException : AggregateException
{
   internal EndpointStoppedOnFatalFailureException(string message, IEnumerable<Exception> failures) : base(message, failures) {}
}
