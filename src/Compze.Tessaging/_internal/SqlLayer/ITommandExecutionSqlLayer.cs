namespace Compze.Tessaging._internal.SqlLayer;

///<summary>The durable runner generation and the last transition of an at-least-once tommand.
/// The caller holds the runner row and the original inbox row in its transaction before changing an attempt.</summary>
interface ITommandExecutionSqlLayer
{
   ///<summary>Holds the generation until the transaction ends. Take a shared lock for journal steps and lock for update<br/>
   /// before any <see cref="WriteRunnerAsync"/> so two writers never have to upgrade shared locks.</summary>
   Task<string?> LockAndReadRunnerAsync(bool forUpdate, CancellationToken cancellationToken);
   Task WriteRunnerAsync(string state, bool creating, CancellationToken cancellationToken);
   ///<summary>Removes the recovery state in the transaction that succeeds the tommand. Its completed inbox row
   /// retains the deduplication identity.</summary>
   Task ForgetSucceededAttemptAsync(TessageId id, CancellationToken cancellationToken);
   Task<string?> ReadAttemptAsync(TessageId id, CancellationToken cancellationToken);
   Task WriteAttemptAsync(TessageId id, string state, bool creating, CancellationToken cancellationToken);
}
