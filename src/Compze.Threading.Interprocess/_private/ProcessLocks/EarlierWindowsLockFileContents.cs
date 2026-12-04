namespace Compze.Threading.Interprocess._private.ProcessLocks;

///<summary>Earlier Windows versions write the holder's description in the lock file and leave it there when it is released.<br/>
/// A new holder records what it found in that file at the start of its sidecar. When an earlier version has since rewritten the file,<br/>
/// that version wrote the last description, even after it exited. Neither the file times nor the descriptions decide ownership.</summary>
sealed class EarlierWindowsLockFileContents
{
   readonly string? _description;
   readonly string _sidecarHeader;

   internal EarlierWindowsLockFileContents(FileStream lockFile)
   {
      _description = DescriptionIn(lockFile);
      //The byte count frames any purpose text, including newlines. The write time distinguishes repeats of the same description.
      _sidecarHeader = _description == null ? "Empty .lock\n" :
         FormattableString.Invariant($".lock {File.GetLastWriteTimeUtc(lockFile.SafeFileHandle).Ticks} {lockFile.Length}\n{_description}\n");
   }

   internal string SidecarFor(string holderDescription) => _sidecarHeader + holderDescription;

   internal string? LastDescription(string? sidecar) =>
      sidecar != null && sidecar.StartsWith(_sidecarHeader, StringComparison.Ordinal) ? sidecar[_sidecarHeader.Length..] : _description;

   internal static string? DescriptionIn(FileStream lockFile)
   {
      if(lockFile.Length == 0) return null;
      using var reader = new StreamReader(lockFile, leaveOpen: true);
      return reader.ReadToEnd();
   }
}
