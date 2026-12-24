using Compze.Internals.Contracts;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>Either another attempt after a delay measured from the recorded failure, or a terminal failure.</summary>
public interface ITommandRetryDecision
{
   internal TimeSpan? Delay { get; }
   public static ITommandRetryDecision GiveUp { get; } = new Decision(null);
   public static ITommandRetryDecision RetryAfter(TimeSpan delay)
   {
      Argument.Assert(delay >= TimeSpan.Zero);
      return new Decision(delay);
   }

   sealed class Decision(TimeSpan? delay) : ITommandRetryDecision
   {
      TimeSpan? ITommandRetryDecision.Delay => delay;
   }
}
