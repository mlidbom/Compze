using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageBus.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The <see cref="IGivingUpContext"/> the endpoint hands <see cref="TommandExecutionPolicy{TTommand}.OnGivingUp"/>.</summary>
sealed class GivingUpContext(HandlingFailure failure, TimeProvider timeProvider) : IGivingUpContext
{
   public HandlingFailure Failure { get; } = failure;
   public TimeProvider TimeProvider { get; } = timeProvider;
}
