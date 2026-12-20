using Compze.Tessaging.Administration;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>The committed failure on which the retry policy decides, including failures from before a restart.</summary>
public interface IFailedTommandHandlingAttempt
{
   TommandHandlingAttemptId Id { get; }
   int FailedHandlingAttempts { get; }
   TimeSpan FailingDuration { get; }
   bool TimedOut { get; }
   HandlingFailure Failure { get; }
}
