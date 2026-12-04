using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

sealed class TommandAttempt(TommandAttemptId id, TommandAttemptId? previous, TommandAttemptRecorder recorder,
                            CancellationToken cancellationToken) : ITommandAttempt
{
   readonly TommandAttemptRecorder _recorder = recorder;
   public TommandAttemptId Id { get; } = id;
   public TommandAttemptId? PreviousAttemptWithoutOutcome { get; } = previous;
   public CancellationToken CancellationToken { get; } = cancellationToken;
   public void RecordAtOnce(IStrictlyLocalTommand record) => _recorder.Record(record, CancellationToken);
   public Task RecordAtOnceAsync(IStrictlyLocalTommand record) => _recorder.RecordAsync(record, CancellationToken);
}
