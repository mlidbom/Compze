using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>How the endpoint runs one registration's tries and what the terminal failure transaction sends.</summary>
public sealed class TommandExecutionPolicy<TTommand> where TTommand : IAtLeastOnceTommand
{
   ///<summary>Time from the beginning of a try until cancellation is requested. Its slot stays occupied until it returns.</summary>
   public required TimeSpan CancelTryAfter { get; init; }
   public required int MaximumConcurrentTries { get; init; }
   public required IRetryPolicy<TTommand> RetryPolicy { get; init; }
   public Func<TTommand, HandlingFailure, TommandHandlerResult>? OnGivingUp { get; init; }
}
