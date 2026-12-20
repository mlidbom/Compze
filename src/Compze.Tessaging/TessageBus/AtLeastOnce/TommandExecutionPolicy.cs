using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>How the endpoint runs one registration's handling attempts and what the terminal failure transaction sends.</summary>
public sealed class TommandExecutionPolicy<TTommand> where TTommand : IAtLeastOnceTommand
{
   ///<summary>Time from the beginning of a handling attempt until cancellation is requested. Its slot stays occupied until it<br/>
   /// returns.</summary>
   public required TimeSpan CancelHandlingAttemptAfter { get; init; }
   public required int MaximumConcurrentHandlingAttempts { get; init; }
   public required IRetryPolicy<TTommand> RetryPolicy { get; init; }

   ///<summary>Builds the result that completes the tommand once <see cref="RetryPolicy"/> gives up on it: its tessages commit together<br/>
   /// with the tommand's failed mark. It is passed the tommand and an <see cref="IGivingUpContext"/>, with the failure of the last attempt<br/>
   /// and the endpoint's clock. None gives an empty result.</summary>
   ///<remarks>It runs outside any transaction or unit of work, and a crash can have it run again for the same failure: keep it free<br/>
   /// of side effects.</remarks>
   public Func<TTommand, IGivingUpContext, TommandHandlerResult>? OnGivingUp { get; init; }
}
