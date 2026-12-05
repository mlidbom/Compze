namespace Compze.Threading.Interprocess._private.ProcessLocks;

///<summary>The Windows lock's <c>.holder</c> file records what the holder took the lock for. Earlier versions wrote that information<br/>
/// in the lock file itself. A new holder includes what it found there in its sidecar header. If the lock file has since changed,<br/>
/// the earlier version wrote the last description, even after its process exits.</summary>
sealed class WindowsProcessLockHolderDescriptionFile(string path)
{
   readonly string _path = path;

   internal void Write(FileStream lockFile, string holderDescription)
   {
      //The OS lock serializes writers. Readers can finish with the previous description while this one replaces it whole.
      var pending = _path + ".pending";
      File.WriteAllText(pending, HeaderFor(lockFile, ReadEarlierVersionsDescription(lockFile)) + holderDescription);
      File.Move(pending, _path, overwrite: true);
   }

   internal string? LastDescription(FileStream lockFile)
   {
      var earlierDescription = ReadEarlierVersionsDescription(lockFile);
      if(!File.Exists(_path)) return earlierDescription;
      using var reader = new StreamReader(File.Open(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
      var sidecar = reader.ReadToEnd();
      var header = HeaderFor(lockFile, earlierDescription);
      return sidecar.StartsWith(header, StringComparison.Ordinal) ? sidecar[header.Length..] : earlierDescription;
   }

   ///<summary>The byte count frames any purpose text, including newlines. The write time distinguishes repeats of the same description.<br/>
   /// It is compared for equality only. The operating system's lock decides ownership.</summary>
   static string HeaderFor(FileStream lockFile, string? earlierDescription) =>
      earlierDescription == null ? "Empty .lock\n" :
         FormattableString.Invariant($".lock {File.GetLastWriteTimeUtc(lockFile.SafeFileHandle).Ticks} {lockFile.Length}\n{earlierDescription}\n");

   internal static string? ReadEarlierVersionsDescription(FileStream lockFile)
   {
      if(lockFile.Length == 0) return null;
      using var reader = new StreamReader(lockFile, leaveOpen: true);
      return reader.ReadToEnd();
   }
}
