using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageBus.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._internal.AtLeastOnce;

///<summary>The recovery state of an admitted at-least-once tommand: its current attempt, and how its attempts have failed so far.<br/>
/// A begun attempt has permission to act outside the database, a recorded failure awaits a policy decision, and a delayed retry<br/>
/// has a committed UTC deadline. Stored in columns of the tommand's inbox row from its first attempt on.</summary>
sealed class AttemptState(int number, Guid generation, Phase phase, int failedHandlingAttempts, TimeSpan failingTime,
                          DateTime? retryDueUtc = null, DateTime? lastFailureUtc = null, bool lastFailureWasTimeout = false,
                          string? exceptionType = null, string? message = null, string? stackTrace = null)
{
   ///<summary>The current attempt's number: 1 for the first.</summary>
   internal int Number { get; } = number;

   ///<summary>The tommand runner generation that began the current attempt.</summary>
   internal Guid Generation { get; } = generation;

   internal Phase Phase { get; } = phase;
   internal int FailedHandlingAttempts { get; } = failedHandlingAttempts;

   ///<summary>How long the tommand's handling has been failing, as its retry policy counts it: the attempts that failed and the waits<br/>
   /// before their retries.</summary>
   internal TimeSpan FailingTime { get; } = failingTime;

   ///<summary>When the next attempt may begin: only in <see cref="Phase.Retry"/>.</summary>
   internal DateTime? RetryDueUtc { get; } = retryDueUtc;

   ///<summary>When the last failed attempt failed, if one has.</summary>
   internal DateTime? LastFailureUtc { get; } = lastFailureUtc;

   internal bool LastFailureWasTimeout { get; } = lastFailureWasTimeout;

   ///<summary>The full name of the type of the exception the last failed attempt failed with.</summary>
   internal string? ExceptionType { get; } = exceptionType;

   ///<summary>The message of the exception the last failed attempt failed with.</summary>
   internal string? Message { get; } = message;

   ///<summary>The stack trace of the exception the last failed attempt failed with.</summary>
   internal string? StackTrace { get; } = stackTrace;

   ///<summary>The next attempt after <paramref name="previous"/>, or the first, begun by <paramref name="generation"/>: it keeps the<br/>
   /// last failure, until an attempt of its own fails.</summary>
   internal static AttemptState Begin(Guid generation, AttemptState? previous) =>
      previous == null
         ? new(1, generation, Phase.Began, 0, TimeSpan.Zero)
         : new(previous.Number + 1, generation, Phase.Began, previous.FailedHandlingAttempts, previous.FailingTimeAtNextAttempt,
               lastFailureUtc: previous.LastFailureUtc, lastFailureWasTimeout: previous.LastFailureWasTimeout,
               exceptionType: previous.ExceptionType, message: previous.Message, stackTrace: previous.StackTrace);

   TimeSpan FailingTimeAtNextAttempt => FailingTime + (Phase == Phase.Retry ? RetryDueUtc!.Value - LastFailureUtc!.Value : TimeSpan.Zero);

   internal AttemptState Failed(HandlingFailure failure, TimeSpan elapsed, DateTime utc, bool timedOut) =>
      new(Number, Generation, Phase.AwaitingPolicy, FailedHandlingAttempts + 1, FailingTime + elapsed, lastFailureUtc: utc, lastFailureWasTimeout: timedOut,
          exceptionType: failure.ExceptionType, message: failure.Message, stackTrace: failure.StackTrace);

   internal AttemptState RetryAfter(TimeSpan delay) =>
      new(Number, Generation, Phase.Retry, FailedHandlingAttempts, FailingTime, LastFailureUtc!.Value + delay, LastFailureUtc, LastFailureWasTimeout, ExceptionType, Message, StackTrace);

   ///<summary>Each attempt has one transition into each phase. A repeated write can recognize that exact transition after losing its acknowledgement.</summary>
   internal bool IsSameTransitionAs(AttemptState? other) =>
      other != null && Generation == other.Generation && Number == other.Number && Phase == other.Phase;

   internal HandlingFailure LastFailure => new(ExceptionType!, Message!, StackTrace!);
   internal IFailedTommandHandlingAttempt FailureOf(TessageId id) => new FailedAttempt(new TommandHandlingAttemptId(id, Number), this);

   sealed class FailedAttempt(TommandHandlingAttemptId id, AttemptState state) : IFailedTommandHandlingAttempt
   {
      public TommandHandlingAttemptId Id { get; } = id;
      public int FailedHandlingAttempts { get; } = state.FailedHandlingAttempts;
      public TimeSpan FailingDuration { get; } = state.FailingTime;
      public bool TimedOut { get; } = state.LastFailureWasTimeout;
      public HandlingFailure Failure { get; } = state.LastFailure;
   }
}
