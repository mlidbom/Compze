using Compze.Threading;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>The file operations of a memory image state store with its storage in files run on the disk (<see cref="FilesOnDisk"/>), or on an in-memory file system<br/>
/// for specifications (<see cref="InMemoryFileSystem"/>). Every path is a full path.</summary>
///<remarks>Each operation does what the <see cref="File"/> or <see cref="Directory"/> method of the same name does on the disk, so the<br/>
/// store works the same on either.</remarks>
interface IFileSystem
{
   bool FileExists(string file);

   bool FolderExists(string folder);

   ///<summary>Creates <paramref name="folder"/>, and each folder above it that doesn't exist yet.</summary>
   void CreateFolder(string folder);

   ///<summary>The files in <paramref name="folder"/>, and in the folders under it when <paramref name="includeSubfolders"/>, each with<br/>
   /// its length and last write time, which listing the folder gives without opening the files, and its path relative to<br/>
   /// <paramref name="folder"/>.</summary>
   IReadOnlyList<ListedFile> GetFiles(string folder, bool includeSubfolders);

   ///<summary>The length and last write time of <paramref name="file"/>, as listing its folder gives them.</summary>
   FileStamp GetStamp(string file);

   string ReadAllText(string file);

   byte[] ReadAllBytes(string file);

   ///<summary>Writes <paramref name="content"/> in UTF-8 without a byte order mark, replacing the file if there is one.</summary>
   void WriteAllText(string file, string content);

   void WriteAllBytes(string file, byte[] content);

   ///<summary>Renames <paramref name="from"/> to <paramref name="to"/>, as one operation, replacing <paramref name="to"/> if<br/>
   /// <paramref name="overwrite"/>, and failing if it exists otherwise.</summary>
   void Move(string from, string to, bool overwrite);

   ///<summary>Deletes <paramref name="file"/>, and does nothing if there is no such file.</summary>
   void Delete(string file);

   ///<summary>Takes the lock of the store whose metadata folder is <paramref name="metadataFolder"/>, creating the folder if need be, for<br/>
   /// <paramref name="purpose"/>: the lock of its files, which one memory image at a time holds, whichever process on the machine it is in.<br/>
   /// Waits at most <paramref name="waitTimeout"/> for another holder to release it, and returns the hold, whose disposal releases it: or<br/>
   /// null if another holder still holds it.</summary>
   IDisposable? TryTakeStoreLock(string metadataFolder, string purpose, WaitTimeout waitTimeout);

   ///<summary>Who holds the lock of the store whose metadata folder is <paramref name="metadataFolder"/>, as it recorded itself: what for, which<br/>
   /// process, on which machine, and since when. Read when <see cref="TryTakeStoreLock"/> returns null.</summary>
   string? FindStoreLockHolder(string metadataFolder);

   ///<summary>Now, by the clock that gives the files their last write times.</summary>
   DateTime UtcNow { get; }

   ///<summary>When the machine the files are on last started. A power loss or a system crash restarts it, and can tear what was written to<br/>
   /// the files before it and not yet flushed to the disk: see <see cref="OpenStoreMarker"/>.</summary>
   DateTime MachineStartTimeUtc { get; }
}
