using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>The endpoint's independent local tommand execution, composed with its at-least-once attempts
/// to commit a record before the outside action.</summary>
sealed class TommandAttemptRecorder(Action<IStrictlyLocalTommand, CancellationToken> record, Func<IStrictlyLocalTommand, CancellationToken, Task> recordAsync)
{
   internal Action<IStrictlyLocalTommand, CancellationToken> Record { get; } = record;
   internal Func<IStrictlyLocalTommand, CancellationToken, Task> RecordAsync { get; } = recordAsync;
}
