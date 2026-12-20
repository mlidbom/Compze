using System.Data.Common;
using Compze.Teventive.MemoryImageStateStore._internal.SqlLayer;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Threading;
using Compze.Threading.Tasks;

namespace Compze.Teventive.MemoryImageStateStore._private.Tables;

///<summary>The <see cref="ITaggregateTables"/> of the domain database whose SQL <see cref="IMemoryImageStateStoreSqlLayer"/> is: holds them<br/>
/// with the lock a memory image's first load takes (<see cref="TaggregateTableStorage"/>).</summary>
sealed class TaggregateTables : ITaggregateTables
{
   readonly IMemoryImageStateStoreSqlLayer _sqlLayer;

   internal TaggregateTables(IMemoryImageStateStoreSqlLayer sqlLayer) => _sqlLayer = sqlLayer;

   public async Task RunHoldingTheTablesAsync(string purpose, WaitTimeout waitingAtMost, Func<DbConnection, CancellationToken, Task> batch, CancellationToken cancellationToken = default)
   {
      if(!await _sqlLayer.TryRunWithTablesLockedAsync(purpose, waitingAtMost, session => batch(session, cancellationToken), cancellationToken).caf())
         throw CreateLockTimeoutException(purpose, await _sqlLayer.GetDatabaseDescriptionAsync().caf(), await _sqlLayer.FindTablesLockHolderAsync().caf(), waitingAtMost);
   }

   ///<summary>The lock timeout of the batch for <paramref name="purpose"/>, which waited <paramref name="timeout"/> for the tables in<br/>
   /// <paramref name="databaseDescription"/>, which another still holds: <paramref name="holder"/>, as that holder recorded itself as it took their lock.</summary>
   static TimeoutException CreateLockTimeoutException(string purpose, string databaseDescription, string? holder, WaitTimeout timeout) =>
      new($"The memory image state store with its storage in {TaggregateTableStorage.GetStorageLocation(databaseDescription)} is held by another, which the batch for {purpose} waited {timeout} for to release it: "
        + $"its lock is held {StorageLockDiagnostics.GetHolderDescription(holder)}. The batch didn't run. "
        + "One memory image at a time uses the tables, from its first load until its container is disposed, and a batch holds them while it runs.");
}
