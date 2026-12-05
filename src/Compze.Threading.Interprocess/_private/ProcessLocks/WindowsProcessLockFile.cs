using System.Runtime.Versioning;

namespace Compze.Threading.Interprocess._private.ProcessLocks;

///<summary>A Windows holder locks one byte beyond the lock file's contents. Its handle only needs read access, so ordinary readers<br/>
/// can keep the file open throughout a hand-over. Sharing for reading also excludes earlier Compze holders, which open the same file for writing.</summary>
[SupportedOSPlatform("windows")]
sealed class WindowsProcessLockFile : ProcessLockFile
{
   const long OwnershipByte = long.MaxValue - 1;
   const int LockViolation = unchecked((int)0x80070021);
   const int SharingViolation = unchecked((int)0x80070020);

   readonly WindowsProcessLockHolderDescriptionFile _holderDescriptionFile;

   internal WindowsProcessLockFile(string name, DirectoryInfo directory) : base(name, directory) =>
      _holderDescriptionFile = new WindowsProcessLockHolderDescriptionFile(HolderDescriptionFilePath);

   protected override FileStream? TryOpenAsItsHolder()
   {
      FileStream? file = null;
      try
      {
         file = File.Open(LockFilePath, FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);
         file.Lock(OwnershipByte, 1);
         var heldFile = file;
         file = null;
         return heldFile;
      }
      catch(IOException exception) when(exception.HResult is LockViolation or SharingViolation)
      {
         return null;
      }
      finally
      {
         file?.Dispose();
      }
   }

   protected override void WriteTheHolderDescription(FileStream lockFile, string holderDescription) =>
      _holderDescriptionFile.Write(lockFile, holderDescription);

   internal override string? LastHoldersDescription()
   {
      if(!File.Exists(LockFilePath)) return null;

      using var file = OpenUnlessAnEarlierHolderIsWriting();
      if(file != null) return _holderDescriptionFile.LastDescription(file);

      using var earlierHoldersFile = File.Open(LockFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
      return WindowsProcessLockHolderDescriptionFile.ReadEarlierVersionsDescription(earlierHoldersFile);
   }

   FileStream? OpenUnlessAnEarlierHolderIsWriting()
   {
      try
      {
         return File.Open(LockFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
      }
      catch(IOException exception) when(exception.HResult == SharingViolation)
      {
         return null;
      }
   }
}
