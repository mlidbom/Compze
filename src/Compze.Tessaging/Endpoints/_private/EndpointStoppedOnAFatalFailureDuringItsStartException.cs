namespace Compze.Tessaging.Endpoints._private;

///<summary>What the start of an endpoint (<see cref="IEndpoint.StartAsync"/>) throws when the endpoint stops on a fatal failure of its own<br/>
/// machinery while the start runs, once the endpoint has stopped: its inner exception is what <see cref="IEndpoint.Stopped"/> faults with.<br/>
/// Not a cancellation, which the start's caller would read as its own: nothing the caller did ended the start.</summary>
class EndpointStoppedOnAFatalFailureDuringItsStartException : Exception
{
   internal EndpointStoppedOnAFatalFailureDuringItsStartException(EndpointConfiguration endpoint, Exception whatTheEndpointStoppedOn)
      : base($"The start of endpoint '{endpoint.Name}' ({endpoint.Id}) was ended by a fatal failure of the endpoint's own machinery, which stopped the endpoint: the inner exception is what it stopped on, which its {nameof(IEndpoint.Stopped)} task faults with too. A stopped endpoint never starts again: build a new one from its declaration.",
             whatTheEndpointStoppedOn) {}
}
