using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>The disk implementation of <see cref="IFileSystem"/> uses <see cref="File"/> and <see cref="Directory"/>.</summary>
///<remarks>The store's lock is an <see cref="IProcessLock"/> in its own folder, <c>memory-image-state-store.lock</c>, which the operating system<br/>
/// releases when its holder's process dies: only one store can hold the lock, even within a single process.</remarks>
sealed class FilesOnDisk : IFileSystem
{
   internal static readonly FilesOnDisk Instance = new();

   const string StoreLockName = "memory-image-state-store";

   FilesOnDisk() {}

   public bool FileExists(string file) => File.Exists(file);

   public bool FolderExists(string folder) => Directory.Exists(folder);

   public void CreateFolder(string folder) => Directory.CreateDirectory(folder);

   public IReadOnlyList<ListedFile> GetFiles(string folder, bool includeSubfolders) =>
      [..new DirectoryInfo(folder).EnumerateFiles("*", includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                                  .Select(it => new ListedFile(it.FullName, Path.GetRelativePath(folder, it.FullName), it.Length, it.LastWriteTimeUtc))];

   public FileStamp GetStamp(string file)
   {
      var info = new FileInfo(file);
      return new FileStamp(info.Length, info.LastWriteTimeUtc);
   }

   public string ReadAllText(string file) => File.ReadAllText(file);

   public byte[] ReadAllBytes(string file) => File.ReadAllBytes(file);

   public void WriteAllText(string file, string content) => File.WriteAllText(file, content);

   public void WriteAllBytes(string file, byte[] content) => File.WriteAllBytes(file, content);

   public void Move(string from, string to, bool overwrite) => File.Move(from, to, overwrite);

   public void Delete(string file)
   {
      if(File.Exists(file)) File.Delete(file); //File.Delete throws when the file's folder is gone, which counts as no such file here.
   }

   public IDisposable? TryTakeStoreLock(string metadataFolder, string purpose, WaitTimeout waitTimeout) => CreateStoreLock(metadataFolder).TryTake(purpose, waitTimeout);

   public string? FindStoreLockHolder(string metadataFolder) => CreateStoreLock(metadataFolder).FindLastHolderDescription();

   ///<summary>Disk stamps and machine uptime come from the operating system. Comparing them to a simulated time could<br/>
   /// discard the recovery marker before the operating system has written the files to disk.</summary>
   public DateTime UtcNow => TimeProvider.System.GetUtcNow().UtcDateTime;

   ///<summary>Now, less the time since the machine started, as <see cref="Environment.TickCount64"/> counts it.</summary>
   ///<remarks>A clock set forward moves it later, as does a sleep on Linux and macOS, whose count leaves it out: at worst a store then reads<br/>
   /// every file once without need. A clock set back after a restart, as by a flat clock battery, moves it earlier, and can hide the restart.</remarks>
   public DateTime MachineStartTimeUtc => UtcNow - TimeSpan.FromMilliseconds(Environment.TickCount64);

   static IProcessLock CreateStoreLock(string metadataFolder) => IProcessLock.New(new FileInfo(Path.Combine(Directory.CreateDirectory(metadataFolder).FullName, $"{StoreLockName}.lock")));
}
