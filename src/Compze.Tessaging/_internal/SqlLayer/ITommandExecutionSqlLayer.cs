using Compze.Tessaging.TessageBus._internal.AtLeastOnce;

namespace Compze.Tessaging._internal.SqlLayer;

///<summary>The durable runner generation and the last transition of an at-least-once tommand.<br/>
/// The caller holds the runner row and the original inbox row in its transaction before changing an attempt.</summary>
interface ITommandExecutionSqlLayer
{
   ///<summary>Holds the generation until the transaction ends. Take a shared lock for journal steps and lock for update<br/>
   /// before any <see cref="WriteRunnerOwnershipAsync"/> so two writers never have to upgrade shared locks. Null before the<br/>
   /// endpoint's first <see cref="WriteRunnerOwnershipAsync"/> with <c>creating</c>.</summary>
   Task<TommandRunnerOwnershipState?> LockAndReadRunnerOwnershipAsync(bool forUpdate, CancellationToken cancellationToken);
   Task WriteRunnerOwnershipAsync(TommandRunnerOwnershipState ownership, bool creating, CancellationToken cancellationToken);
   ///<summary>The tommand's attempt state, from the columns of its inbox row: null before its first attempt began.</summary>
   Task<AttemptState?> ReadAttemptAsync(TessageId id, CancellationToken cancellationToken);

   ///<summary>Stores <paramref name="attempt"/> in the columns of the tommand's unhandled inbox row, the count of failed attempts, the<br/>
   /// failing duration and the last failure included. The row's deletion, as the tommand is handled, removes it.</summary>
   Task WriteAttemptAsync(TessageId id, AttemptState attempt, CancellationToken cancellationToken);
}
