namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The files a memory image state store kept in files keeps in its own folder about being open on its files, apart from what its<br/>
/// commits and loads leave there: its lock, on Unix the file beside it in which the lock's holder records itself, and the marker that the<br/>
/// store is open, which a start after a power loss finds, and which can outlast the store by a minute.</summary>
static class TheStoresLockAndOpenMarker
{
   ///<summary>Whether <paramref name="path"/>, a path or a file name, is one of them.</summary>
   internal static bool Include(string path) => Path.GetFileName(path) is "memory-image-state-store.lock" or "memory-image-state-store.lock.holder" or "memory-image-state-store.open";
}
