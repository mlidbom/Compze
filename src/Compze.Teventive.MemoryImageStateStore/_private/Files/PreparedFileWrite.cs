using Compze.Internals.Contracts;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Threading.ResourceAccess;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>A prepared write to a memory image state store with its storage in files includes each taggregate's file written whole under a temporary name in the<br/>
/// store's metadata folder, waiting for the commit to rename it, and the files to delete. What can fail, serializing and writing, has<br/>
/// happened when the write is prepared.</summary>
///<remarks>A unit of work's write commits in one of two ways. By default the files take part in the transaction as its one durable<br/>
/// participant, <see cref="DurableFileParticipant"/>, and the write commits as the transaction's decision, before the unit of<br/>
/// work commits: <see cref="CommitSinglePhase"/>. Where the consumer has allowed the files in transactions that also<br/>
/// write a database (<see cref="TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase"/>), it commits when the unit of work<br/>
/// commits: <see cref="Commit"/>. A write of every taggregate anew (<see cref="IMemoryImageStateStore.WriteAllToStorage"/>) commits outside<br/>
/// any transaction: <see cref="CommitWithoutTransaction"/>. Either way, the write is under way until <see cref="Complete"/>, and the store's<br/>
/// lock is held until then.</remarks>
sealed class PreparedFileWrite : IPreparedWrite
{
   readonly IFileSystem _files;
   readonly string _storeFolder;
   readonly string _metadataFolder;
   readonly IThreadShared<StoredFiles> _storedFiles;
   readonly StorageLock.ActiveWrite _activeWrite;
   readonly List<SavedFile> _saved = [];
   readonly List<(Guid Id, string File)> _deleted = [];
   bool _isSinglePhaseParticipant;
   bool _hasCommitted;

   internal PreparedFileWrite(IFileSystem files, string storeFolder, string metadataFolder, IThreadShared<StoredFiles> storedFiles, StorageLock.ActiveWrite activeWrite)
   {
      _files = files;
      _storeFolder = storeFolder;
      _metadataFolder = metadataFolder;
      _storedFiles = storedFiles;
      _activeWrite = activeWrite;
   }

   ///<summary>Writes <paramref name="content"/> under a temporary name, to become <paramref name="file"/>, the file of the taggregate<br/>
   /// <paramref name="id"/>, at the commit.</summary>
   internal void Save(Guid id, string file, byte[] content)
   {
      _files.CreateFolder(_metadataFolder);
      _files.CreateFolder(Path.GetDirectoryName(file)!);
      var saved = new SavedFile(id, Path.Combine(_metadataFolder, $"{Guid.NewGuid():N}{CommitJournal.TemporaryFileExtension}"), file);
      _saved.Add(saved);
      _files.WriteAllBytes(saved.TemporaryFile, content);
      saved.Stamp = _files.GetStamp(saved.TemporaryFile);
   }

   ///<summary>Deletes the file of the taggregate <paramref name="id"/> at the commit.</summary>
   internal void Delete(Guid id)
   {
      var file = _storedFiles.Locked(it => it.FindPath(id));
      State.Assert(file != null, $"Taggregate {id} is to be deleted, and the store knows no file of it.");
      _deleted.Add((id, file));
   }

   bool IsEmpty => _saved.Count == 0 && _deleted.Count == 0;

   ///<summary>Has the write commit as its transaction's decision, <see cref="CommitSinglePhase"/>, called by the files'<br/>
   /// durable participant, instead of when the unit of work commits.</summary>
   internal void MarkEnlistedForSinglePhaseCommit() => _isSinglePhaseParticipant = true;

   ///<summary>The unit of work commits: commits the write, unless it committed as its transaction's decision, which comes first.</summary>
   ///<remarks>The unit of work's transaction is committing, and can no longer fail. So a failure here, before the journal is written<br/>
   /// or after, stops the process: the next start either finishes the write from the journal, or deletes the temporary files of a<br/>
   /// commit that has no journal.</remarks>
   public void Commit()
   {
      if(_isSinglePhaseParticipant)
      {
         State.Assert(_hasCommitted, $"The write of a memory image state store with its storage in files, in {_storeFolder}, committed as its transaction's decision, and yet hadn't when the unit of work committed.");
         return;
      }

      if(IsEmpty) return;
      try
      {
         CreateJournal().WriteAndApply(_metadataFolder);
         RecordCommit();
      }
#pragma warning disable CA1031 //A failure while committing is surfaced by stopping the process: the transaction can no longer fail.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         StopProcess(exception);
      }
   }

   ///<summary>Commits the write as its transaction's decision: <see cref="WriteAndApplyJournal"/>.</summary>
   internal void CommitSinglePhase()
   {
      WriteAndApplyJournal();
      _hasCommitted = true;
   }

   ///<summary>Commits the write by itself, with no transaction to decide: <see cref="WriteAndApplyJournal"/>.</summary>
   internal void CommitWithoutTransaction()
   {
      if(IsEmpty) return;
      WriteAndApplyJournal();
   }

   ///<summary>Writes the journal, which is the commit, then applies it.</summary>
   ///<remarks>A failure before the journal is written deletes the temporary files and throws, so nothing is written. A failure after<br/>
   /// it stops the process, as in <see cref="Commit"/>: the journal is written, so the write has happened, and only the next start can<br/>
   /// finish it.</remarks>
   void WriteAndApplyJournal()
   {
      string journalFile;
      var journal = CreateJournal();
      try
      {
         journalFile = journal.Write(_metadataFolder);
      }
      catch
      {
         Discard();
         throw;
      }

      try
      {
         journal.ApplyAndDelete(journalFile);
         RecordCommit();
      }
#pragma warning disable CA1031 //A failure after the journal is written is surfaced by stopping the process: the write has happened, and only the next start can finish it.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         StopProcess(exception);
      }
   }

   //todo: A write of one file and no deletion needs no journal: renaming its temporary file over the taggregate's file is all or nothing
   //   already. Most commits write one file, and it would take them from about five file operations to two. Noticed during the taggregate
   //   store spike, 2026-11-17: not designed.
   CommitJournal CreateJournal() => new(_files, _storeFolder, _saved.Select(it => (it.TemporaryFile, it.File)), _deleted.Select(it => it.File));

   ///<summary>Records each file the commit wrote, with the length and last write time its temporary file had, which renaming preserves,<br/>
   /// and removes each deleted file from the index.</summary>
   void RecordCommit() =>
      _storedFiles.Locked(it =>
      {
         foreach(var saved in _saved) it.Record(saved.Id, saved.File, saved.Stamp._assert().NotNull());
         foreach(var deleted in _deleted) it.Remove(deleted.Id);
      });

   void StopProcess(Exception exception) =>
      Environment.FailFast($"A memory image state store with its storage in files failed to commit a write of its files in {_storeFolder}. The process stops so that the next start can finish the write from its journal, or discard it if no journal was written.", exception);

   ///<summary>Deletes the temporary files: the unit of work rolled back, or the write failed before its journal was written.</summary>
   public void Discard()
   {
      foreach(var saved in _saved) _files.Delete(saved.TemporaryFile);
   }

   ///<summary>The write has committed, or been discarded, or its unit of work's outcome is in doubt: it writes no file any more.</summary>
   public void Complete() => _activeWrite.End();

   ///<summary>A taggregate's file, written under a temporary name until the commit renames it.</summary>
   sealed class SavedFile(Guid id, string temporaryFile, string file)
   {
      internal Guid Id { get; } = id;
      internal string TemporaryFile { get; } = temporaryFile;
      internal string File { get; } = file;

      ///<summary>The temporary file's length and last write time once it is written, which the file retains when it is renamed.</summary>
      internal FileStamp? Stamp { get; set; }
   }
}
