using System.Diagnostics;
using System.Text;
using Compze.SystemBX;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>An in-memory file system, for specifications: a memory image state store composed with<br/>
/// <see cref="TaggregateFilesBuilderTestingExtensions.UseInMemoryFileSystem(TaggregateFilesBuilder)"/> writes and reads its files here instead of on the disk, one such<br/>
/// file system for each container. It is also the <see cref="IInMemoryFileSystem"/> through which a specification reads and changes them.</summary>
///<remarks>The store's lock is always free: a store composed on another container's in-memory file system, to start again on the same files,<br/>
/// takes it whether or not that container's store is still open.<br/>
/// A folder exists only as the paths of the files in it. Paths are compared as full paths, ignoring case, as on Windows.<br/>
/// Each write gives the file a last write time later than any given before, so that two writes within one tick of the container's<br/>
/// clock still differ, so the store can detect a changed file on reload and when using a load cache. A restart of the machine<br/>
/// (<see cref="RestartMachine"/>) is later than every write before it in the same way.</remarks>
sealed class InMemoryFileSystem(TimeProvider clock) : IFileSystem, IInMemoryFileSystem
{
   static readonly UTF8Encoding Utf8WithoutByteOrderMark = new(encoderShouldEmitUTF8Identifier: false);
   readonly IThreadShared<NonThreadSafeFiles> _files = IThreadShared.New(new NonThreadSafeFiles(clock));

   public IReadOnlyCollection<string> Paths => _files.Locked(IReadOnlyCollection<string> (it) => [..it.ByPath.Keys]);

   public bool FileExists(string file) => _files.Locked(it => it.ByPath.ContainsKey(GetFullPath(file)));

   public bool FolderExists(string folder) => _files.Locked(it => it.ByPath.Keys.Any(path => IsInFolder(path, folder, includeSubfolders: true)));

   public void CreateFolder(string folder) {} //A folder exists only as the paths of the files in it.

   public IReadOnlyList<ListedFile> GetFiles(string folder, bool includeSubfolders) =>
      _files.Locked(IReadOnlyList<ListedFile> (it) =>
                       [..it.ByPath.Where(file => IsInFolder(file.Key, folder, includeSubfolders))
                            .Select(file => new ListedFile(file.Key, Path.GetRelativePath(GetFullPath(folder), file.Key), file.Value.Content.Length, file.Value.LastWriteTimeUtc))]);

   public FileStamp GetStamp(string file)
   {
      var stored = GetStoredFile(file);
      return new FileStamp(stored.Content.Length, stored.LastWriteTimeUtc);
   }

   public string ReadAllText(string file)
   {
      using var reader = new StreamReader(new MemoryStream(ReadAllBytes(file)), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
      return reader.ReadToEnd();
   }

   public byte[] ReadAllBytes(string file) => [..GetStoredFile(file).Content];

   StoredFile GetStoredFile(string file) => _files.Locked(it => it.ByPath.TryGetValue(GetFullPath(file), out var stored) ? stored : throw CreateFileNotFoundException(file));

   public void WriteAllText(string file, string content) => WriteAllBytes(file, Utf8WithoutByteOrderMark.GetBytes(content));

   public void WriteAllBytes(string file, byte[] content) => _files.Locked(it => it.Write(GetFullPath(file), [..content]));

   public void Move(string from, string to, bool overwrite) =>
      _files.Locked(it =>
      {
         var (fullFrom, fullTo) = (GetFullPath(from), GetFullPath(to));
         if(!it.ByPath.Remove(fullFrom, out var moved)) throw CreateFileNotFoundException(from);
         if(!overwrite && it.ByPath.ContainsKey(fullTo))
         {
            it.ByPath.Add(fullFrom, moved);
            throw new IOException($"Cannot create a file when that file already exists: '{to}'.");
         }

         it.ByPath.Remove(fullTo);
         it.ByPath.Add(fullTo, moved);
      });

   public void Delete(string file) => _files.Locked(it => it.ByPath.Remove(GetFullPath(file)));

   public DateTime GetLastWriteTimeUtc(string path) => GetStoredFile(path).LastWriteTimeUtc;

   public void SetLastWriteTimeUtc(string path, DateTime lastWriteTimeUtc) =>
      _files.Locked(it =>
      {
         var full = GetFullPath(path);
         if(!it.ByPath.TryGetValue(full, out var stored)) throw CreateFileNotFoundException(path);
         it.ByPath[full] = new StoredFile(stored.Content, lastWriteTimeUtc);
      });

   ///<summary>Before any write, until <see cref="RestartMachine"/> is called.</summary>
   public DateTime MachineStartTimeUtc => _files.Locked(it => it.MachineStartTimeUtc);

   public void RestartMachine() => _files.Locked(it => it.RestartMachine());

   public DateTime UtcNow => _files.Locked(it => it.UtcNow);

   public IDisposable TryTakeStoreLock(string metadataFolder, string purpose, WaitTimeout waitTimeout) => NoOpStoreLock.Instance;

   ///<summary>Never called because the store's lock is always free.</summary>
   public string FindStoreLockHolder(string metadataFolder) => throw new UnreachableException("The lock of a store whose files are on an in-memory file system is always free.");

   static string GetFullPath(string path) => Path.GetFullPath(path);

   static bool IsInFolder(string file, string folder, bool includeSubfolders)
   {
      var folderWithSeparator = Path.TrimEndingDirectorySeparator(GetFullPath(folder)) + Path.DirectorySeparatorChar;
      return file.StartsWithOrdinalIgnoreCase(folderWithSeparator)
          && (includeSubfolders || !file.AsSpan(folderWithSeparator.Length).Contains(Path.DirectorySeparatorChar));
   }

   static FileNotFoundException CreateFileNotFoundException(string file) => new($"Could not find file '{file}'.", file);

   sealed class NonThreadSafeFiles(TimeProvider clock)
   {
      DateTime _lastTimestampUtc = DateTime.MinValue;
      readonly TimeProvider _clock = clock;

      internal Dictionary<string, StoredFile> ByPath { get; } = new(StringComparer.OrdinalIgnoreCase);

      internal DateTime MachineStartTimeUtc { get; private set; } = DateTime.MinValue;

      internal void Write(string file, byte[] content)
      {
         ByPath.Remove(file);
         ByPath.Add(file, new StoredFile(content, GetNextTimestampUtc()));
      }

      internal void RestartMachine() => MachineStartTimeUtc = GetNextTimestampUtc();

      internal DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

      ///<summary>Now, or, if that is no later than the time given before, a tick after it.</summary>
      DateTime GetNextTimestampUtc()
      {
         var now = UtcNow;
         return _lastTimestampUtc = now > _lastTimestampUtc ? now : _lastTimestampUtc.AddTicks(1);
      }
   }

   ///<summary>A file's content, and when it was last written.</summary>
   sealed class StoredFile(byte[] content, DateTime lastWriteTimeUtc)
   {
      internal byte[] Content { get; } = content;
      internal DateTime LastWriteTimeUtc { get; } = lastWriteTimeUtc;
   }

   ///<summary>The hold of a lock that nothing else can take.</summary>
   sealed class NoOpStoreLock : IDisposable
   {
      internal static readonly NoOpStoreLock Instance = new();
      public void Dispose() {}
   }
}
