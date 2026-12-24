using System.Text.Json;
using Compze.Internals.Contracts;
using Compze.SystemBX;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>A file commit journal lists each temporary file and its destination, and each file to<br/>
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
   const string TemporaryJournalExtension = ".journal-being-written";
   internal const string TemporaryFileExtension = ".being-written";

   readonly IFileSystem _files;
   readonly string _storeFolder;
   readonly Content _content;

   CommitJournal(IFileSystem files, string storeFolder, Content content)
   {
      _files = files;
      _storeFolder = storeFolder;
      _content = content;
   }

   ///<summary>A journal of renaming each of <paramref name="renames"/>, a temporary file and the file it becomes, and of deleting<br/>
   /// each of <paramref name="deletions"/>, all full paths under <paramref name="storeFolder"/>, in <paramref name="files"/>.</summary>
   internal CommitJournal(IFileSystem files, string storeFolder, IEnumerable<(string TemporaryFile, string File)> renames, IEnumerable<string> deletions)
      : this(files,
             storeFolder,
             new Content
             {
                Renames = [..renames.Select(it => new Rename { From = GetRelativePath(storeFolder, it.TemporaryFile), To = GetRelativePath(storeFolder, it.File) })],
                Deletions = [..deletions.Select(it => GetRelativePath(storeFolder, it))]
             }) {}

   ///<summary>Writes the journal into <paramref name="metadataFolder"/>, applies it, then deletes it.</summary>
   internal void WriteAndApply(string metadataFolder) => ApplyAndDelete(Write(metadataFolder));

   ///<summary>Writes the journal into <paramref name="metadataFolder"/>, and returns its path. This commits the write.<br/>
   /// <see cref="ApplyAndDelete"/>, or the next start after a crash, applies the changes.</summary>
   internal string Write(string metadataFolder)
   {
      var temporaryJournal = Path.Combine(metadataFolder, $"{Guid.NewGuid():N}{TemporaryJournalExtension}");
      var journal = Path.ChangeExtension(temporaryJournal, JournalExtension);
      _files.WriteAllText(temporaryJournal, JsonSerializer.Serialize(_content));
      _files.Move(temporaryJournal, journal, overwrite: false);
      return journal;
   }

   ///<summary>Applies the journal <see cref="Write"/> wrote as <paramref name="journal"/>, then deletes it.</summary>
   internal void ApplyAndDelete(string journal)
   {
      Apply();
      _files.Delete(journal);
   }

   ///<summary>Finishes each commit whose journal a crash left in <paramref name="metadataFolder"/>, then deletes the temporary files of<br/>
   /// commits that never wrote one, in <paramref name="files"/>.</summary>
   internal static void FinishInterruptedCommits(IFileSystem files, string storeFolder, string metadataFolder)
   {
      if(!files.FolderExists(metadataFolder)) return;
      foreach(var journal in files.GetFiles(metadataFolder, includeSubfolders: false).Select(it => it.FullPath).Where(it => it.EndsWithOrdinalIgnoreCase(JournalExtension)))
      {
         new CommitJournal(files, storeFolder, ReadContent(journal)).Apply();
         files.Delete(journal);
      }

      foreach(var temporaryFile in files.GetFiles(metadataFolder, includeSubfolders: false).Select(it => it.FullPath).Where(IsUncommittedTemporaryFile)) files.Delete(temporaryFile);

      static bool IsUncommittedTemporaryFile(string file) =>
         file.EndsWithOrdinalIgnoreCase(TemporaryFileExtension) || file.EndsWithOrdinalIgnoreCase(TemporaryJournalExtension);

      Content ReadContent(string journal)
      {
         try
         {
            return JsonSerializer.Deserialize<Content>(files.ReadAllText(journal))._assert().NotNull();
         }
         catch(JsonException exception)
         {
            throw CreateTornJournalException(journal, exception);
         }
      }
   }

   ///<summary>The failure of a start that finds <paramref name="journal"/> isn't JSON, as <paramref name="exception"/> says: a crash of the<br/>
   /// process leaves a journal whole or none, under its temporary name, so a power loss or a system crash most likely tore it.</summary>
   static InvalidOperationException CreateTornJournalException(string journal, JsonException exception) =>
      new($"The memory image state store can't read {journal}, the journal of a commit a crash interrupted: {exception.Message} "
        + "A power loss or a system crash most likely tore it: the store doesn't flush its journals and files to the disk. That commit may be partly done, some of its files in place and others not. "
        + "If the store's files are in version control, restore them from there, and delete the journal. Otherwise delete the journal, accepting that the files may hold part of that commit. "
        + "The store then starts without finishing it, and deletes its temporary files.",
          exception);

   ///<summary>Renames each temporary file that still exists, and deletes each file to delete that still exists: a crash may have come<br/>
   /// after some of them, so applying a journal again does only what is left.</summary>
   void Apply()
   {
      foreach(var rename in _content.Renames)
      {
         var from = GetFullPath(rename.From);
         if(!_files.FileExists(from)) continue;
         var to = GetFullPath(rename.To);
         _files.CreateFolder(Path.GetDirectoryName(to)!);
         FileOperationRetry.RetryOnFileContention(() => _files.Move(from, to, overwrite: true));
      }

      foreach(var deletion in _content.Deletions.Select(GetFullPath).Where(_files.FileExists))
         FileOperationRetry.RetryOnFileContention(() => _files.Delete(deletion));
   }

   string GetFullPath(string relative) => Path.GetFullPath(Path.Combine(_storeFolder, relative));

   static string GetRelativePath(string storeFolder, string file) => Path.GetRelativePath(storeFolder, file);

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
