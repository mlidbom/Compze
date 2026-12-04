using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>Decides when the inbox should try a failed tommand again. The decision may be requested again after
/// a crash, so implementations must be repeatable and side-effect free.</summary>
public interface IRetryPolicy<in TTommand> where TTommand : IAtLeastOnceTommand
{
   ITommandRetryDecision AfterFailure(TTommand tommand, IFailedTommandAttempt failedTry);
}
