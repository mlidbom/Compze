namespace Compze.Tessaging.Endpoints.Exceptions;

///<summary>Thrown when <see cref="IEndpoint.AwaitReadinessAsync"/> times out: the endpoint could still not reach<br/>
/// a handler for every awaited type. The message names each type still unavailable and what the endpoint knows of its<br/>
/// peers about it — a known peer serving it that is down, or no peer ever discovered serving it: almost certainly a<br/>
/// deployment or configuration error. Public because it reaches the awaiting application code — typically a startup<br/>
/// sequence deciding to abort — which must be able to catch it.</summary>
public class EndpointNotReadyException(string message) : Exception(message);
