using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging._private.HandlerAvailability;

///<summary>Why a send stopped waiting for a handler to become available, as the exception it then throws says it.</summary>
sealed class HandlerWaitEndReason
{
   ///<summary>The endpoint's stop has ended its discovery of other endpoints, so waiting any longer could change nothing.</summary>
   internal static readonly HandlerWaitEndReason EndpointStop = new(
      "That could not change any more, since the endpoint was stopping. "
      + $"Let an endpoint discover the endpoints it sends to before stopping it: {nameof(IEndpoint)}.{nameof(IEndpoint.AwaitReadinessAsync)} waits for that.");

   internal static HandlerWaitEndReason FromTimeout(TimeSpan timeout) => new($"That did not change within the endpoint's handler-availability timeout (waited {timeout.TotalSeconds:0.###}s).");

   ///<summary>One sentence or more, to follow the sentence that says which handler was missing or ambiguous.</summary>
   internal string Description { get; }

   HandlerWaitEndReason(string description) => Description = description;
}
