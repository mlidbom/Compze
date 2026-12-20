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
      if(!await _sqlLayer.TryRunHoldingTheTablesLockAsync(purpose, waitingAtMost, session => batch(session, cancellationToken), cancellationToken).caf())
         throw Refusal(purpose, await _sqlLayer.TheDatabaseAsync().caf(), await _sqlLayer.TablesLockHolderAsync().caf(), waitingAtMost);
   }

   ///<summary>The refusal of the batch for <paramref name="purpose"/>, which waited <paramref name="waited"/> for the tables in<br/>
   /// <paramref name="theDatabase"/>, which another still holds: <paramref name="holder"/>, as that holder recorded itself as it took their lock.</summary>
   static TimeoutException Refusal(string purpose, string theDatabase, string? holder, WaitTimeout waited) =>
      new($"The memory image state store with its storage in {TaggregateTableStorage.WhereItIsKeptIn(theDatabase)} is held by another, which the batch for {purpose} waited {waited} for to release it: "
        + $"its lock is held {StorageHeldByAnother.AsRecorded(holder)}. The batch didn't run. "
        + "One memory image at a time uses the tables, from its first load until its container is disposed, and a batch holds them while it runs.");
}
