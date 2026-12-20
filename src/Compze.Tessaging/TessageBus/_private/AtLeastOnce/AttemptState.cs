using System.Text.Json;
using Compze.Tessaging.Administration;
using Compze.Tessaging.TessageBus.AtLeastOnce;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The recovery state of an admitted tommand. A begun try has permission to act outside the database,
/// a recorded failure awaits a policy decision, and a delayed retry has a committed UTC deadline.</summary>
sealed class AttemptState(int number, Guid generation, Phase stage, int failedTries, TimeSpan failingTime,
                          DateTime? dueUtc = null, DateTime? failureUtc = null, bool timedOut = false,
                          string? exceptionType = null, string? message = null, string? stackTrace = null)
{
   public int Number { get; } = number;
   public Guid Generation { get; } = generation;
   public Phase Stage { get; } = stage;
   public int FailedTries { get; } = failedTries;
   public TimeSpan FailingTime { get; } = failingTime;
   public DateTime? DueUtc { get; } = dueUtc;
   public DateTime? FailureUtc { get; } = failureUtc;
   public bool TimedOut { get; } = timedOut;
   public string? ExceptionType { get; } = exceptionType;
   public string? Message { get; } = message;
   public string? StackTrace { get; } = stackTrace;

   internal static AttemptState Begin(Guid generation, AttemptState? previous) =>
      new((previous?.Number ?? 0) + 1, generation, Phase.Began, previous?.FailedTries ?? 0, previous?.FailingTimeAtNextTry ?? TimeSpan.Zero);

   TimeSpan FailingTimeAtNextTry => FailingTime + (Stage == Phase.Retry ? DueUtc!.Value - FailureUtc!.Value : TimeSpan.Zero);

   internal AttemptState Failed(HandlingFailure failure, TimeSpan elapsed, DateTime utc, bool timedOut) =>
      new(Number, Generation, Phase.AwaitingPolicy, FailedTries + 1, FailingTime + elapsed, failureUtc: utc, timedOut: timedOut,
          exceptionType: failure.ExceptionType, message: failure.Message, stackTrace: failure.StackTrace);

   internal AttemptState RetryAfter(TimeSpan delay) =>
      new(Number, Generation, Phase.Retry, FailedTries, FailingTime, FailureUtc!.Value + delay, FailureUtc, TimedOut, ExceptionType, Message, StackTrace);

   ///<summary>Each try has one transition into each phase. A repeated write can recognize that exact transition after losing its acknowledgement.</summary>
   internal bool IsSameTransitionAs(AttemptState? other) =>
      other != null && Generation == other.Generation && Number == other.Number && Stage == other.Stage;

   internal HandlingFailure LastFailure => new(ExceptionType!, Message!, StackTrace!);
   internal string Serialize() => JsonSerializer.Serialize(this);
   internal static AttemptState? Read(string? json) => json == null ? null : JsonSerializer.Deserialize<AttemptState>(json)!;
   internal IFailedTommandHandlingAttempt FailureOf(TessageId id) => new FailedAttempt(new TommandHandlingAttemptId(id, Number), this);

   sealed class FailedAttempt(TommandHandlingAttemptId id, AttemptState state) : IFailedTommandHandlingAttempt
   {
      public TommandHandlingAttemptId Id { get; } = id;
      public int FailedHandlingAttempts { get; } = state.FailedTries;
      public TimeSpan FailingDuration { get; } = state.FailingTime;
      public bool TimedOut { get; } = state.TimedOut;
      public HandlingFailure Failure { get; } = state.LastFailure;
   }
}
