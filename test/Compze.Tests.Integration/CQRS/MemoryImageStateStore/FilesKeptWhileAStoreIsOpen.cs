namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The files a memory image state store kept in files keeps in its own folder for as long as it is open on its files, apart from what its<br/>
/// commits and loads leave there: its lock, on Unix the file beside it in which the lock's holder records itself, and the marker that the<br/>
/// store is open, which a start after a power loss finds.</summary>
static class FilesKeptWhileAStoreIsOpen
{
   ///<summary>Whether <paramref name="path"/>, a path or a file name, is one of them.</summary>
   internal static bool Include(string path) => Path.GetFileName(path) is "memory-image-state-store.lock" or "memory-image-state-store.lock.holder" or "memory-image-state-store.open";
}
