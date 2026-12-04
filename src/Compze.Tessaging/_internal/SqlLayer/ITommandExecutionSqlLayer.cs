namespace Compze.Tessaging._internal.SqlLayer;

///<summary>The durable runner generation and the last transition of an at-least-once tommand.
/// The caller holds the runner row and the original inbox row in its transaction before changing an attempt.</summary>
interface ITommandExecutionSqlLayer
{
   Task<string?> LockAndReadRunnerAsync(CancellationToken cancellationToken);
   Task WriteRunnerAsync(string state, bool creating, CancellationToken cancellationToken);
   ///<summary>Removes the recovery state in the transaction that succeeds the tommand. Its completed inbox row
   /// retains the deduplication identity.</summary>
   Task ForgetSucceededAttemptAsync(TessageId id, CancellationToken cancellationToken);
   Task<string?> ReadAttemptAsync(TessageId id, CancellationToken cancellationToken);
   Task WriteAttemptAsync(TessageId id, string state, bool creating, CancellationToken cancellationToken);
}
