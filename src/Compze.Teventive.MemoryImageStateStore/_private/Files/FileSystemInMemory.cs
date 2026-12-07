using System.Diagnostics;
using System.Text;
using Compze.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore.Testing;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>A file system in memory, for specifications: a memory image state store composed with<br/>
/// <see cref="TaggregateFilesBuilderTestingCE.OnAFileSystemInMemory(TaggregateFilesBuilder)"/> writes and reads its files here instead of on the disk, one such<br/>
/// file system for each container. It is also the <see cref="IFileSystemInMemory"/> through which a specification reads and changes them.</summary>
///<remarks>The store's lock is always free: a store composed on another container's file system in memory, to start again on the same files,<br/>
/// takes it whether or not that container's store is still open.<br/>
/// A folder exists only as the paths of the files in it. Paths are compared as full paths, ignoring case, as on Windows.<br/>
/// Each write gives the file a last write time later than any given before, so that two writes within one tick of the system's<br/>
/// clock still differ, as the store needs to tell a changed file, at a reload and from a cache of its start. A restart of the machine<br/>
/// (<see cref="RestartTheMachine"/>) is later than every write before it in the same way. Its clock is the system's, moved on by the time<br/>
/// let pass (<see cref="LetTimePass"/>).</remarks>
sealed class FileSystemInMemory : IFileSystem, IFileSystemInMemory
{
   static readonly UTF8Encoding Utf8WithoutByteOrderMark = new(encoderShouldEmitUTF8Identifier: false);
   readonly IThreadShared<NonThreadSafeFiles> _files = IThreadShared.New(new NonThreadSafeFiles());

   public IReadOnlyCollection<string> Paths => _files.Locked(IReadOnlyCollection<string> (it) => [..it.ByPath.Keys]);

   public bool FileExists(string file) => _files.Locked(it => it.ByPath.ContainsKey(Full(file)));

   public bool FolderExists(string folder) => _files.Locked(it => it.ByPath.Keys.Any(path => IsIn(path, folder, includingSubfolders: true)));

   public void CreateFolder(string folder) {} //A folder exists only as the paths of the files in it.

   public IReadOnlyList<ListedFile> FilesIn(string folder, bool includingSubfolders) =>
      _files.Locked(IReadOnlyList<ListedFile> (it) =>
                       [..it.ByPath.Where(file => IsIn(file.Key, folder, includingSubfolders))
                            .Select(file => new ListedFile(file.Key, Path.GetRelativePath(Full(folder), file.Key), file.Value.Content.Length, file.Value.LastWriteTimeUtc))]);

   public FileStamp StampOf(string file)
   {
      var stored = Stored(file);
      return new FileStamp(stored.Content.Length, stored.LastWriteTimeUtc);
   }

   public string ReadAllText(string file)
   {
      using var reader = new StreamReader(new MemoryStream(ReadAllBytes(file)), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
      return reader.ReadToEnd();
   }

   public byte[] ReadAllBytes(string file) => [..Stored(file).Content];

   StoredFile Stored(string file) => _files.Locked(it => it.ByPath.TryGetValue(Full(file), out var stored) ? stored : throw NoSuchFile(file));

   public void WriteAllText(string file, string content) => WriteAllBytes(file, Utf8WithoutByteOrderMark.GetBytes(content));

   public void WriteAllBytes(string file, byte[] content) => _files.Locked(it => it.Write(Full(file), [..content]));

   public void Move(string from, string to, bool overwrite) =>
      _files.Locked(it =>
      {
         var (fullFrom, fullTo) = (Full(from), Full(to));
         if(!it.ByPath.Remove(fullFrom, out var moved)) throw NoSuchFile(from);
         if(!overwrite && it.ByPath.ContainsKey(fullTo))
         {
            it.ByPath.Add(fullFrom, moved);
            throw new IOException($"Cannot create a file when that file already exists: '{to}'.");
         }

         it.ByPath.Remove(fullTo);
         it.ByPath.Add(fullTo, moved);
      });

   public void Delete(string file) => _files.Locked(it => it.ByPath.Remove(Full(file)));

   public DateTime GetLastWriteTimeUtc(string path) => Stored(path).LastWriteTimeUtc;

   public void SetLastWriteTimeUtc(string path, DateTime lastWriteTimeUtc) =>
      _files.Locked(it =>
      {
         var full = Full(path);
         if(!it.ByPath.TryGetValue(full, out var stored)) throw NoSuchFile(path);
         it.ByPath[full] = new StoredFile(stored.Content, lastWriteTimeUtc);
      });

   ///<summary>Before any write, until <see cref="RestartTheMachine"/> is called.</summary>
   public DateTime WhenTheMachineStartedUtc => _files.Locked(it => it.WhenTheMachineStartedUtc);

   public void RestartTheMachine() => _files.Locked(it => it.RestartTheMachine());

   public DateTime UtcNow => _files.Locked(it => it.UtcNow);

   public void LetTimePass(TimeSpan duration)
   {
      Argument.Assert(duration > TimeSpan.Zero, () => $"Time can only pass forward on a file system in memory: {duration} is no time to let pass.");
      _files.Locked(it => it.LetTimePass(duration));
   }

   public IDisposable TryTakeTheStoresLock(string ownFolder, string purpose, WaitTimeout waitTimeout) => NoLockToRelease.Instance;

   ///<summary>Never asked: the store's lock is always free.</summary>
   public string HolderOfTheStoresLock(string ownFolder) => throw new UnreachableException("The lock of a store whose files are on a file system in memory is always free.");

   static string Full(string path) => Path.GetFullPath(path);

   static bool IsIn(string file, string folder, bool includingSubfolders)
   {
      var folderWithSeparator = Path.TrimEndingDirectorySeparator(Full(folder)) + Path.DirectorySeparatorChar;
      return file.StartsWith(folderWithSeparator, StringComparison.OrdinalIgnoreCase)
          && (includingSubfolders || !file.AsSpan(folderWithSeparator.Length).Contains(Path.DirectorySeparatorChar));
   }

   static FileNotFoundException NoSuchFile(string file) => new($"Could not find file '{file}'.", file);

   sealed class NonThreadSafeFiles
   {
      DateTime _lastTimeGivenUtc = DateTime.MinValue;
      TimeSpan _timeLetPass = TimeSpan.Zero;

      internal Dictionary<string, StoredFile> ByPath { get; } = new(StringComparer.OrdinalIgnoreCase);

      internal DateTime WhenTheMachineStartedUtc { get; private set; } = DateTime.MinValue;

      internal void Write(string file, byte[] content)
      {
         ByPath.Remove(file);
         ByPath.Add(file, new StoredFile(content, NextTimeUtc()));
      }

      internal void RestartTheMachine() => WhenTheMachineStartedUtc = NextTimeUtc();

      internal DateTime UtcNow => DateTime.UtcNow + _timeLetPass;

      internal void LetTimePass(TimeSpan duration) => _timeLetPass += duration;

      ///<summary>Now, or, if that is no later than the time given before, a tick after it.</summary>
      DateTime NextTimeUtc()
      {
         var now = UtcNow;
         return _lastTimeGivenUtc = now > _lastTimeGivenUtc ? now : _lastTimeGivenUtc.AddTicks(1);
      }
   }

   ///<summary>A file's content, and when it was last written.</summary>
   sealed class StoredFile(byte[] content, DateTime lastWriteTimeUtc)
   {
      internal byte[] Content { get; } = content;
      internal DateTime LastWriteTimeUtc { get; } = lastWriteTimeUtc;
   }

   ///<summary>The hold of a lock that nothing else can take.</summary>
   sealed class NoLockToRelease : IDisposable
   {
      internal static readonly NoLockToRelease Instance = new();
      public void Dispose() {}
   }
}
