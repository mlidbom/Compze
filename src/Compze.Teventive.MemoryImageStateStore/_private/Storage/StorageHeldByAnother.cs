using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>What a memory image state store says when another holds its storage, such as its folder or its tables: one memory image at a time<br/>
/// uses a store's storage, which the first to load it takes, and holds until its container is disposed. A store's tables may also be held<br/>
/// for a batch (<see cref="ITaggregateTables.RunHoldingTheTablesAsync"/>), while it runs.</summary>
static class StorageHeldByAnother
{
   ///<summary>What the lock of a store's storage is held for, by the memory image that holds it, for the store kept in <paramref name="whereItIsKept"/>.</summary>
   internal static string PurposeOfTheLock(string whereItIsKept) => $"the memory image state store with its storage in {whereItIsKept}";

   ///<summary>The refusal of a memory image whose store, kept in <paramref name="whereItIsKept"/>, waited <paramref name="waited"/> for its storage,<br/>
   /// which another still holds: <paramref name="holder"/>, as that holder recorded itself as it took the storage's lock.</summary>
   internal static TimeoutException Refusal(string whereItIsKept, string? holder, WaitTimeout waited) =>
      new($"The memory image state store with its storage in {whereItIsKept} is held by another{(waited == WaitTimeout.Zero ? "" : $", which this one waited {waited} for to release it")}: "
        + $"its lock is held {AsRecorded(holder)}. "
        + "One memory image at a time uses a store's storage: the first to load it holds it until its container is disposed."
        + (waited == WaitTimeout.Zero
              ? $" To have a memory image wait for the holder to release it, as in a hand-over between processes, declare {nameof(MemoryImageStateStoreBuilder.WaitingForAnotherMemoryImageToReleaseTheStorage)}(...) where the store is composed."
              : ""));

   ///<summary>Who holds the lock of a store's storage, as <paramref name="holder"/> recorded itself as it took it, such as<br/>
   /// <c>for ..., by process 4242 (Orders.Host) on SERVER7, since ...</c>: or, for a holder that hasn't recorded itself, why it may not have.</summary>
   internal static string AsRecorded(string? holder) =>
      holder ?? "by a holder that hasn't recorded itself: either it took the lock this instant, or its record is gone, "
               + "as when the storage that holds the record was emptied while it held the lock, such as a database that a pool emptied while a test still used it";
}
