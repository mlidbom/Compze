using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

sealed class TommandAttempt(TommandAttemptId id, TommandAttemptId? previous, IIndependentLocalTypermediaNavigator navigator,
                            CancellationToken cancellationToken) : ITommandAttempt
{
   public TommandAttemptId Id { get; } = id;
   public TommandAttemptId? PreviousAttemptWithoutOutcome { get; } = previous;
   public CancellationToken CancellationToken { get; } = cancellationToken;
   public void RecordAtOnce(IStrictlyLocalTommand record) => navigator.Execute(record, CancellationToken);
   public Task RecordAtOnceAsync(IStrictlyLocalTommand record) => navigator.ExecuteAsync(record, CancellationToken);
}
