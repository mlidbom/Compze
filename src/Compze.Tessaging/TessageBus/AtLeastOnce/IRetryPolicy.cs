using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>Decides when the inbox should attempt to handle a failed tommand again. The decision may be requested again after
/// a crash, so implementations must be repeatable and side-effect free.</summary>
public interface IRetryPolicy<in TTommand> where TTommand : IAtLeastOnceTommand
{
   ITommandRetryDecision AfterFailure(TTommand tommand, IFailedTommandHandlingAttempt failedAttempt);
}
