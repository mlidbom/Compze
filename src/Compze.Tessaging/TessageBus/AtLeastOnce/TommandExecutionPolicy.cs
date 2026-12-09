using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>How the endpoint runs one registration's tries and what the terminal failure transaction sends.</summary>
public sealed class TommandExecutionPolicy<TTommand> where TTommand : IAtLeastOnceTommand
{
   ///<summary>Time from the beginning of a try until cancellation is requested. Its slot stays occupied until it returns.</summary>
   public required TimeSpan CancelTryAfter { get; init; }
   public required int MaximumConcurrentTries { get; init; }
   public required IRetryPolicy<TTommand> RetryPolicy { get; init; }

   ///<summary>Builds the result that completes the tommand once <see cref="RetryPolicy"/> gives up on it: its tessages commit together<br/>
   /// with the tommand's failed mark. It is handed the tommand and an <see cref="IGivingUpContext"/>, with the failure of the last try<br/>
   /// and the endpoint's clock. None gives an empty result.</summary>
   ///<remarks>It runs outside any transaction or unit of work, and a crash can have it run again for the same failure: keep it free<br/>
   /// of side effects.</remarks>
   public Func<TTommand, IGivingUpContext, TommandHandlerResult>? OnGivingUp { get; init; }
}
