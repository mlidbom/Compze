using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>A running attempt to handle a tommand. Declare it as a handler dependency to observe cancellation, reconcile a previous outside
/// effect, or commit a short record before acting.</summary>
public interface ITommandHandlingAttempt
{
   TommandHandlingAttemptId Id { get; }
   TommandHandlingAttemptId? PreviousAttemptWithoutOutcome { get; }
   CancellationToken CancellationToken { get; }
   ///<summary>Commits <paramref name="record"/> in its own local unit of work before returning.</summary>
   void CommitRecord(IStrictlyLocalTommand record);
   Task CommitRecordAsync(IStrictlyLocalTommand record);
}
