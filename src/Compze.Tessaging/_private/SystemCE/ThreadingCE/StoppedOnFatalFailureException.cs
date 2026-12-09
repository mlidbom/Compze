using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.SystemCE.ThreadingCE;

///<summary>The fatal failures a stop on a fatal failure reports through <see cref="IEndpoint.Stopped"/>, or a plain container's<br/>
/// <see cref="Engine.ILocalTessagingEngine.Stopped"/>, or after cleanup. A report while work is still running includes the final-join<br/>
/// timeout and, for an endpoint, its process-lock status.</summary>
class StoppedOnFatalFailureException : AggregateException
{
   internal StoppedOnFatalFailureException(string message, IEnumerable<Exception> failures) : base(message, failures) {}
}
