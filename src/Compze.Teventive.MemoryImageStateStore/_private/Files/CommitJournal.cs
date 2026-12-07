using System.Text.Json;
using Compze.Contracts;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>The journal of one commit of a memory image state store kept in files: each temporary file with the file it becomes, and each file to<br/>
/// delete. It is written, whole, before any of them is renamed or deleted, so the journal is the commit: once it exists, the write<br/>
/// has happened, and a start after a crash finishes it.</summary>
///<remarks>The paths are relative to the store's folder, so a journal still works if the folder has moved since the crash.<br/>
/// A journal is first written under a temporary name and then renamed, so a crash while writing it leaves no journal: that<br/>
/// commit didn't happen, and its temporary files are deleted at the next start.<br/>
/// Neither the journal nor the files are flushed to the disk, so a crash of the process is all a journal is sure to outlive. A power loss or a<br/>
/// system crash can tear it, and the next start then fails, naming the journal and saying what to do.</remarks>
sealed class CommitJournal
{
   const string JournalExtension = ".journal";
   const string JournalBeingWrittenExtension = ".journal-being-written";
   internal const string TemporaryFileExtension = ".being-written";
   const int AttemptsAtAFileAnotherProgramHolds = 20;
   static readonly TimeSpan PauseBetweenAttempts = TimeSpan.FromMilliseconds(100);

   readonly IFileSystem _files;
   readonly string _storesFolder;
   readonly Content _content;

   CommitJournal(IFileSystem files, string storesFolder, Content content)
   {
      _files = files;
      _storesFolder = storesFolder;
      _content = content;
   }

   ///<summary>A journal of renaming each of <paramref name="renames"/>, a temporary file and the file it becomes, and of deleting<br/>
   /// each of <paramref name="deletions"/>, all full paths under <paramref name="storesFolder"/>, in <paramref name="files"/>.</summary>
   internal CommitJournal(IFileSystem files, string storesFolder, IEnumerable<(string TemporaryFile, string File)> renames, IEnumerable<string> deletions)
      : this(files,
             storesFolder,
             new Content
             {
                Renames = [..renames.Select(it => new Rename { From = Relative(storesFolder, it.TemporaryFile), To = Relative(storesFolder, it.File) })],
                Deletions = [..deletions.Select(it => Relative(storesFolder, it))]
             }) {}

   ///<summary>Writes the journal into <paramref name="ownFolder"/>, carries it out, then deletes it.</summary>
   internal void WriteAndCarryOut(string ownFolder) => CarryOutAndDelete(Write(ownFolder));

   ///<summary>Writes the journal into <paramref name="ownFolder"/>, and gives its file: once it returns, the commit has happened, and<br/>
   /// <see cref="CarryOutAndDelete"/>, or the next start after a crash, makes it.</summary>
   internal string Write(string ownFolder)
   {
      var journalBeingWritten = Path.Combine(ownFolder, $"{Guid.NewGuid():N}{JournalBeingWrittenExtension}");
      var journal = Path.ChangeExtension(journalBeingWritten, JournalExtension);
      _files.WriteAllText(journalBeingWritten, JsonSerializer.Serialize(_content));
      _files.Move(journalBeingWritten, journal, overwrite: false);
      return journal;
   }

   ///<summary>Carries out the journal <see cref="Write"/> wrote as <paramref name="journal"/>, then deletes it.</summary>
   internal void CarryOutAndDelete(string journal)
   {
      CarryOut();
      _files.Delete(journal);
   }

   ///<summary>Finishes each commit whose journal a crash left in <paramref name="ownFolder"/>, then deletes the temporary files of<br/>
   /// commits that never wrote one, in <paramref name="files"/>.</summary>
   internal static void FinishInterruptedCommits(IFileSystem files, string storesFolder, string ownFolder)
   {
      if(!files.FolderExists(ownFolder)) return;
      foreach(var journal in files.FilesIn(ownFolder, includingSubfolders: false).Select(it => it.FullPath).Where(it => it.EndsWith(JournalExtension, StringComparison.OrdinalIgnoreCase)))
      {
         new CommitJournal(files, storesFolder, ContentOf(journal)).CarryOut();
         files.Delete(journal);
      }

      foreach(var leftOver in files.FilesIn(ownFolder, includingSubfolders: false).Select(it => it.FullPath).Where(IsLeftOverByACommitThatNeverHappened)) files.Delete(leftOver);

      static bool IsLeftOverByACommitThatNeverHappened(string file) =>
         file.EndsWith(TemporaryFileExtension, StringComparison.OrdinalIgnoreCase) || file.EndsWith(JournalBeingWrittenExtension, StringComparison.OrdinalIgnoreCase);

      Content ContentOf(string journal)
      {
         try
         {
            return JsonSerializer.Deserialize<Content>(files.ReadAllText(journal))._assert().NotNull();
         }
         catch(JsonException exception)
         {
            throw TornJournal(journal, exception);
         }
      }
   }

   ///<summary>The failure of a start that finds <paramref name="journal"/> isn't JSON, as <paramref name="exception"/> says: a crash of the<br/>
   /// process leaves a journal whole or none, under its temporary name, so a power loss or a system crash most likely tore it.</summary>
   static InvalidOperationException TornJournal(string journal, JsonException exception) =>
      new($"The memory image state store can't read {journal}, the journal of a commit a crash interrupted: {exception.Message} "
        + "A power loss or a system crash most likely tore it: the store doesn't flush its journals and files to the disk. That commit may be partly done, some of its files in place and others not. "
        + "If the store's files are in version control, restore them from there, and delete the journal. Otherwise delete the journal, accepting that the files may hold part of that commit. "
        + "The store then starts without finishing it, and deletes its temporary files.",
          exception);

   ///<summary>Renames each temporary file that still exists, and deletes each file to delete that still exists: a crash may have come<br/>
   /// after some of them, so carrying out a journal again does only what is left.</summary>
   void CarryOut()
   {
      foreach(var rename in _content.Renames)
      {
         var from = Full(rename.From);
         if(!_files.FileExists(from)) continue;
         var to = Full(rename.To);
         _files.CreateFolder(Path.GetDirectoryName(to)!);
         RetriedWhileAnotherProgramHoldsTheFile(() => _files.Move(from, to, overwrite: true));
      }

      foreach(var deletion in _content.Deletions.Select(Full).Where(_files.FileExists))
         RetriedWhileAnotherProgramHoldsTheFile(() => _files.Delete(deletion));
   }

   string Full(string relative) => Path.GetFullPath(Path.Combine(_storesFolder, relative));

   static string Relative(string storesFolder, string file) => Path.GetRelativePath(storesFolder, file);

   ///<summary>Runs <paramref name="fileOperation"/>, trying again for about two seconds while another program holds the file: on<br/>
   /// Windows a virus scanner, an indexer or an editor can open a file just written.</summary>
   internal static void RetriedWhileAnotherProgramHoldsTheFile(Action fileOperation)
   {
      for(var attempt = 1;; attempt++)
      {
         try
         {
            fileOperation();
            return;
         }
         catch(Exception exception) when(attempt < AttemptsAtAFileAnotherProgramHolds && IsHeldByAnotherProgram(exception))
         {
            Thread.Sleep(PauseBetweenAttempts);
         }
      }

      static bool IsHeldByAnotherProgram(Exception exception) =>
         exception is UnauthorizedAccessException or IOException { HResult: SharingViolation or LockViolation };
   }

   const int SharingViolation = unchecked((int)0x80070020);
   const int LockViolation = unchecked((int)0x80070021);

   ///<summary>What a journal file holds.</summary>
   sealed class Content
   {
      public List<Rename> Renames { get; init; } = [];
      public List<string> Deletions { get; init; } = [];
   }

   ///<summary>A temporary file, and the file it becomes, each relative to the store's folder.</summary>
   sealed class Rename
   {
      public string From { get; init; } = "";
      public string To { get; init; } = "";
   }
}
