using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

sealed class TommandHandlingAttempt(TommandHandlingAttemptId id, TommandHandlingAttemptId? previous, TommandAttemptRecorder recorder,
                            CancellationToken cancellationToken) : ITommandHandlingAttempt
{
   readonly TommandAttemptRecorder _recorder = recorder;
   public TommandHandlingAttemptId Id { get; } = id;
   public TommandHandlingAttemptId? PreviousAttemptWithoutOutcome { get; } = previous;
   public CancellationToken CancellationToken { get; } = cancellationToken;
   public void CommitRecord(IStrictlyLocalTommand record) => _recorder.Record(record, CancellationToken);
   public Task CommitRecordAsync(IStrictlyLocalTommand record) => _recorder.RecordAsync(record, CancellationToken);
}
