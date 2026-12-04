namespace Compze.Threading.Interprocess._private.ProcessLocks;

///<summary>The file an <see cref="IProcessLock"/> is: <c>{name}.lock</c> in the lock's directory. Its holder keeps it open in a way that keeps every<br/>
/// other holder out, and the operating system closes it when the holder's process dies. The holder describes itself in the adjacent <c>{name}.holder</c>.</summary>
abstract class ProcessLockFile
{
   internal static ProcessLockFile Named(string name, DirectoryInfo directory) =>
      OperatingSystem.IsWindows() ? new WindowsProcessLockFile(name, directory) : new UnixProcessLockFile(name, directory);

   readonly string _holderDescriptionFilePath;

   protected ProcessLockFile(string name, DirectoryInfo directory)
   {
      LockFilePath = Path.Combine(directory.FullName, $"{name}.lock");
      _holderDescriptionFilePath = Path.Combine(directory.FullName, $"{name}.holder");
   }

   internal string LockFilePath { get; }

   ///<summary>Opens the file as its holder, and writes <paramref name="holderDescription"/> where those who wait read it: or returns null if another<br/>
   /// holder has it open.</summary>
   internal IProcessLockHold? TryHold(string holderDescription)
   {
      var lockFile = TryOpenAsItsHolder();
      try
      {
         if(lockFile == null) return null;

         WriteTheHolderDescription(lockFile, holderDescription);
         var hold = new ProcessLockFileHold(lockFile);
         lockFile = null; //The hold has it now: what follows must not close it.
         return hold;
      }
      finally
      {
         //Unless the hold has it: a lock file whose holder description couldn't be written must not leave the lock held with no hold to release it.
         lockFile?.Dispose();
      }
   }

   ///<summary>What the last holder wrote of what it holds the lock for: null if no holder has written it yet.</summary>
   internal virtual string? LastHoldersDescription() => ReadHolderDescriptionFile();

   protected string? ReadHolderDescriptionFile()
   {
      if(!File.Exists(_holderDescriptionFilePath)) return null;
      using var reader = new StreamReader(File.Open(_holderDescriptionFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
      return reader.ReadToEnd();
   }

   ///<summary>Opens the file in the way that keeps every other holder out: or returns null if another holder has it open so.</summary>
   protected abstract FileStream? TryOpenAsItsHolder();

   ///<summary>Publishes the description after taking the lock, so waiters can read it independently of the holder.</summary>
   protected abstract void WriteTheHolderDescription(FileStream lockFile, string holderDescription);

   protected void WriteHolderDescriptionFile(string contents)
   {
      //The OS lock serializes writers. Readers can finish with the previous description while this one replaces it whole.
      var pending = _holderDescriptionFilePath + ".pending";
      File.WriteAllText(pending, contents);
      File.Move(pending, _holderDescriptionFilePath, overwrite: true);
   }
}
