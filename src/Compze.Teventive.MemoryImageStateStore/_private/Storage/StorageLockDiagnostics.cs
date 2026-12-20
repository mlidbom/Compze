using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>What a memory image state store says when another holds its storage, such as its folder or its tables: one memory image at a time<br/>
/// uses a store's storage, which the first to load it takes, and holds until its container is disposed. A store's tables may also be held<br/>
/// for a batch (<see cref="ITaggregateTables.RunHoldingTheTablesAsync"/>), while it runs.</summary>
static class StorageLockDiagnostics
{
   ///<summary>The lock purpose a memory image records for storage in <paramref name="storageLocation"/>.</summary>
   internal static string GetLockPurpose(string storageLocation) => $"the memory image state store with its storage in {storageLocation}";

   ///<summary>The timeout after a memory image waited <paramref name="timeout"/> for storage in <paramref name="storageLocation"/>,<br/>
   /// which another still holds: <paramref name="holder"/>, as that holder recorded itself as it took the storage's lock.</summary>
   internal static TimeoutException CreateLockTimeoutException(string storageLocation, string? holder, WaitTimeout timeout) =>
      new($"The memory image state store with its storage in {storageLocation} is held by another{(timeout == WaitTimeout.Zero ? "" : $", which this one waited {timeout} for to release it")}: "
        + $"its lock is held {GetHolderDescription(holder)}. "
        + "One memory image at a time uses a store's storage: the first to load it holds it until its container is disposed."
        + (timeout == WaitTimeout.Zero
              ? $" To have a memory image wait for the holder to release it, as in a handover between processes, declare {nameof(MemoryImageStateStoreBuilder.WaitingForAnotherMemoryImageToReleaseTheStorage)}(...) where the store is composed."
              : ""));

   ///<summary>Who holds the lock of a store's storage, as <paramref name="holder"/> recorded itself as it took it, such as<br/>
   /// <c>for ..., by process 4242 (Orders.Host) on SERVER7, since ...</c>: or, for a holder that hasn't recorded itself, why it may not have.</summary>
   internal static string GetHolderDescription(string? holder) =>
      holder ?? "by a holder that hasn't recorded itself: either it took the lock this instant, or its record is gone, "
               + "as when the storage that holds the record was emptied while it held the lock, such as a database that a pool emptied while a test still used it";
}
