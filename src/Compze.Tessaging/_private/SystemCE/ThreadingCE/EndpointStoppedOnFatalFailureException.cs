using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.SystemCE.ThreadingCE;

///<summary>An endpoint stopped on its own, on a fatal failure (<see cref="FatalFailures"/>): what its<br/>
/// <see cref="IEndpoint.Stopped"/> faults with, and what stopping and disposing it throw. Its inner exceptions are the fatal<br/>
/// failures, in the order they were reported, followed by whatever stopping the endpoint threw.</summary>
class EndpointStoppedOnFatalFailureException : AggregateException
{
   internal EndpointStoppedOnFatalFailureException(EndpointConfiguration endpoint, IEnumerable<Exception> failures)
      : base($"Endpoint '{endpoint.Name}' ({endpoint.Id}) stopped on a fatal failure in its own machinery: it retracted its address, and stopped sending, listening and handling. What it had received and not handled waits for its next start.", failures) {}
}
