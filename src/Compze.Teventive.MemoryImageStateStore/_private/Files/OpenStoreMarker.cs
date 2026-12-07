using Compze.Threading.ResourceAccess;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>The file a memory image state store kept in files keeps in its own folder while it is open on its files: written once its first<br/>
/// load has loaded every file, and deleted as the store closes, unless a file it holds may not be on the disk yet. So a start that finds one<br/>
/// finds it left by a store that never closed, or that closed just after a file was written.</summary>
///<remarks>The store writes its files without flushing them to the disk, so a power loss or a system crash can tear what it wrote in the<br/>
/// seconds before, while keeping each file's length and last write time, which are all a load cache compares. A crash of the process alone<br/>
/// tears nothing: what it wrote is with the operating system. So a start that finds a marker written before the machine last started<br/>
/// (<see cref="IFileSystem.WhenTheMachineStartedUtc"/>) reads every file rather than trust a load cache, and a torn file fails it loudly. One<br/>
/// that finds the marker written since trusts the cache: no restart came after the store that left it, which crashed, or closed just after<br/>
/// a file was written. A sleep on Linux or macOS moves the machine's start later as the disk tells it, since the count of time since the<br/>
/// start leaves the sleep out: a marker can then look older than the start, which costs one read of every file without need, and no more.</remarks>
///<remarks>The marker stays until a load has loaded every file, so a start that fails on a torn file leaves it for the next start to find.<br/>
/// What decides is the marker's last write time, which a journaling file system keeps consistent across a crash, as it does the file's<br/>
/// existence: its text, which a power loss can tear, is only for someone who looks in the folder.</remarks>
sealed class OpenStoreMarker
{
   const string FileName = "memory-image-state-store.open";

   ///<summary>How long after a file is written it may not yet be on the disk: Windows writes it within seconds, Linux within about half a<br/>
   /// minute. A rule of thumb with a margin: no operating system promises it.</summary>
   static readonly TimeSpan WhileAWrittenFileMayNotBeOnTheDisk = TimeSpan.FromMinutes(1);

   readonly IFileSystem _files;
   readonly string _file;
   bool _isWrittenByThisStore;

   ///<summary>The marker of the store whose own folder is <paramref name="ownFolder"/>, on <paramref name="files"/>.</summary>
   internal OpenStoreMarker(IFileSystem files, string ownFolder)
   {
      _files = files;
      _file = Path.Combine(ownFolder, FileName);
   }

   ///<summary>Whether the marker was left by a store that never closed, or closed just after a file was written, and written before the<br/>
   /// machine last started: a power loss or a system crash may then have torn files.</summary>
   internal bool IsLeftFromBeforeTheMachineLastStarted =>
      !_isWrittenByThisStore && _files.FileExists(_file) && _files.StampOf(_file).IsWrittenBefore(_files.WhenTheMachineStartedUtc);

   ///<summary>Writes the marker for this store, once it has loaded every file: at its first load that succeeds.</summary>
   internal void WriteOnceEveryFileIsLoaded()
   {
      if(_isWrittenByThisStore) return;
      CommitJournal.RetriedWhileAnotherProgramHoldsTheFile(() => _files.WriteAllText(_file, Text));
      _isWrittenByThisStore = true;
   }

   ///<summary>Deletes the marker as the store closes, if this store wrote it, unless <paramref name="storedFiles"/>, the files the store<br/>
   /// holds, include one written in the last minute (<see cref="WhileAWrittenFileMayNotBeOnTheDisk"/>), which may not be on the disk yet:<br/>
   /// the marker then stays, so a start after a power loss or a system crash that caught that file reads every file. A store that never<br/>
   /// loaded every file leaves the marker it found, for the next start to find.</summary>
   internal void DeleteAsTheStoreClosesUnlessAFileMayNotYetBeOnTheDisk(IThreadShared<StoredFiles> storedFiles)
   {
      if(!_isWrittenByThisStore) return;
      var mayNotBeOnTheDiskIfWrittenSince = _files.UtcNow - WhileAWrittenFileMayNotBeOnTheDisk;
      if(storedFiles.Locked(it => it.HoldsAFileWrittenSince(mayNotBeOnTheDiskIfWrittenSince))) return;
      CommitJournal.RetriedWhileAnotherProgramHoldsTheFile(() => _files.Delete(_file));
   }

   static string Text => $"A memory image state store in process {Environment.ProcessId} on {Environment.MachineName} has its files open, and deletes this file as it closes, unless it wrote a file in the minute before. "
                       + "A start that finds this file written before the machine last started reads every file once, rather than trust a load cache: a power loss or a system crash may have torn one.";
}
