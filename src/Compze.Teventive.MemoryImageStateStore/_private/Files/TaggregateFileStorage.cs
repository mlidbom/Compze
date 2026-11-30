using System.Transactions;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._private.Migration;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.Taggregates._internal;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>Compze's own storage for a memory image state store: a JSON file for each taggregate, in a folder for each class, each file holding<br/>
/// exactly what Compze's serializer of snapshots (<see cref="ITaggregateSnapshotSerializer"/>) makes of the taggregate's snapshot. A commit writes all its files or<br/>
/// none: see <see cref="CommitJournal"/>.</summary>
///<remarks>Composed with <see cref="MemoryImageStateStoreBuilder.StoredInJsonFiles(DirectoryInfo,Action{TaggregateFilesBuilder})"/>.<br/>
/// Where each file is, is <see cref="TaggregateJsonFiles"/>. The store's own files, the journals, the temporary files and the caches<br/>
/// of a <see cref="ITaggregateFilesLoadCache"/>, are in <see cref="TaggregateJsonFiles.OwnFolderName"/> under the store's folder, on<br/>
/// the same volume as the taggregates' files, so renaming a temporary file moves no data.</remarks>
///<remarks>One memory image at a time uses a store's files: the first load takes the store's lock in its own folder<br/>
/// (<see cref="IFileSystem.TryTakeTheStoresLock"/>), and the storage holds it until disposed, with a <see cref="StorageLock"/>. So no other<br/>
/// process's store, nor another container's in this process, finishes a commit as a crash's, nor writes over the files, while this one uses<br/>
/// them, nor this one over theirs once it is disposed.</remarks>
sealed class TaggregateFileStorage : ITaggregateStorage
{
   const string LoadCacheExtension = ".load-cache";

   readonly TaggregateJsonFiles _jsonFiles;
   readonly SnapshotJson _snapshotJson;
   readonly IReadOnlyDictionary<Type, SnapshotableTaggregateClass> _classes;
   readonly ITaggregateFilesLoadCache? _loadCache;
   readonly IFileSystem _files;
   readonly bool _isAcceptingNonAtomicCommitsWithADatabase;
   readonly WaitTimeout _waitForTheFiles;
   readonly IThreadShared<StoredFiles> _storedFiles = IThreadShared.New(new StoredFiles());
   readonly StorageLock _theStoresLock;
   readonly MoveFromAnEarlierSerializer? _move;

   ///<summary>The storage of <paramref name="classes"/> in files laid out as <paramref name="jsonFiles"/> says, on <paramref name="files"/>:<br/>
   /// the disk, or a file system in memory for specifications. <paramref name="isAcceptingNonAtomicCommitsWithADatabase"/>: as<br/>
   /// <see cref="TaggregateFilesBuilder.AcceptingNonAtomicCommitsWithADatabase"/> declares. The first load waits at most<br/>
   /// <paramref name="waitForTheFiles"/> for another memory image to release them.</summary>
   internal TaggregateFileStorage(TaggregateJsonFiles jsonFiles, MoveFromAnEarlierSerializer? move, ITaggregateSnapshotSerializer serializer, IEnumerable<SnapshotableTaggregateClass> classes, ITaggregateFilesLoadCache? loadCache, IFileSystem files, bool isAcceptingNonAtomicCommitsWithADatabase, WaitTimeout waitForTheFiles)
   {
      _jsonFiles = jsonFiles;
      _files = files;
      _isAcceptingNonAtomicCommitsWithADatabase = isAcceptingNonAtomicCommitsWithADatabase;
      _waitForTheFiles = waitForTheFiles;
      _classes = classes.ToDictionary(it => it.Class);
      _move = move;
      _snapshotJson = new SnapshotJson(serializer, _classes.Values);
      _loadCache = loadCache;
      _theStoresLock = new StorageLock(_jsonFiles.Folder, take: TakeTheStoresLock);
   }

   ///<summary>Takes the store's lock, at the first load, then finishes any commit a crash interrupted, and loads every file of every class:<br/>
   /// from the load cache where it holds the file unchanged, by reading the file otherwise.</summary>
   ///<remarks>The lock comes first: it is what makes every journal and temporary file in the store's own folder a crash's leftovers, since no<br/>
   /// other memory image can be preparing or carrying out a commit there.</remarks>
   public IReadOnlyList<TaggregateSnapshot> LoadAll() => _theStoresLock.WhileLoading<IReadOnlyList<TaggregateSnapshot>>(() =>
   {
      CommitJournal.FinishInterruptedCommits(_files, _jsonFiles.Folder, _jsonFiles.OwnFolder);
      var moves = _move != null && !_files.FileExists(RecordOfTheMove);
      var loaded = moves ? _move!.WhileReadingWhatTheEarlierSerializerWrote(LoadEveryFile) : LoadEveryFile();
      _storedFiles.Locked(it => it.ReplaceWith(loaded.Select(load => (load.Taggregate!.Id.Value, load.File))));
      IReadOnlyList<TaggregateSnapshot> snapshots = [..loaded.Select(it => it.Snapshot)];
      if(moves) WriteAll(snapshots, alsoRecordingTheMove: true);
      return snapshots;
   });

   List<LoadedFile> LoadEveryFile() => _jsonFiles.Classes.SelectMany(LoadTheFilesOf).ToList();

   ///<summary>The file that records that the store moved its files from what an earlier serializer wrote: see<br/>
   /// <see cref="MoveFromAnEarlierSerializer"/>. Beside the classes' folders, not in the store's own folder, so that version control keeps<br/>
   /// it with the files: a clone of files moved and committed must never be moved again, read with the earlier reader.</summary>
   string RecordOfTheMove => Path.Combine(_jsonFiles.Folder, "written-by-compzes-serializer.txt");

   ///<summary>The id under which a commit writes <see cref="RecordOfTheMove"/>, which no taggregate has.</summary>
   static readonly Guid IdOfTheRecordOfTheMove = Guid.Parse("5c2a7d0e-63b1-4f0a-9a8e-2f6d1c4b7e90");

   ///<summary>Takes the store's lock in its own folder, for the first load, waiting at most as long as declared for another memory image to<br/>
   /// release it, or throws that memory image's refusal.</summary>
   IDisposable TakeTheStoresLock() =>
      _files.TryTakeTheStoresLock(_jsonFiles.OwnFolder, StorageHeldByAnotherMemoryImage.PurposeOfTheLock(_jsonFiles.Folder), _waitForTheFiles)
   ?? throw StorageHeldByAnotherMemoryImage.Refusal(_jsonFiles.Folder, _files.HolderOfTheStoresLock(_jsonFiles.OwnFolder), _waitForTheFiles);

   ///<summary>Whether <paramref name="loaded"/> holds the state <paramref name="heldSnapshot"/> holds, as the files hold state: see<br/>
   /// <see cref="SnapshotJson.HoldTheSameState"/>.</summary>
   public bool HoldTheSameState(TaggregateSnapshot loaded, object heldSnapshot) => _snapshotJson.HoldTheSameState(loaded, heldSnapshot);

   IReadOnlyList<LoadedFile> LoadTheFilesOf(FilesOfAClass files)
   {
      var taggregateClass = _classes[files.TaggregateClass];
      if(_loadCache == null) return [..files.Files(_files).Select(file => Load(taggregateClass, file, cachedSnapshot: null))];

      var cacheFile = LoadCacheFileOf(files);
      var cached = OpenTheLoadCache(cacheFile, taggregateClass);
      var loaded = files.Files(_files).Select(file => Load(taggregateClass, file, cached.SnapshotOf(file))).ToList();
      if(cached.ContentAfter([..loaded.Select(it => new LoadedSnapshot(it.File, it.Snapshot.Snapshot))]) is {} content) WriteWhole(cacheFile, content);
      return loaded;
   }

   ICachedFilesOfAClass OpenTheLoadCache(string cacheFile, SnapshotableTaggregateClass taggregateClass)
   {
      try
      {
         return _loadCache!.Open(_files.FileExists(cacheFile) ? _files.ReadAllBytes(cacheFile) : null, taggregateClass.SnapshotType);
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't read its load cache {cacheFile}: {exception.Message} Delete it, and the store starts by reading every file.", exception);
      }
   }

   ///<summary>The file the load cache keeps of <paramref name="files"/>' class in the store's own folder, named by the class's folder.</summary>
   string LoadCacheFileOf(FilesOfAClass files) =>
      Path.Combine(_jsonFiles.OwnFolder, Uri.EscapeDataString(files.RelativeFolder.Replace(Path.DirectorySeparatorChar, '/')) + LoadCacheExtension);

   ///<summary>Writes <paramref name="content"/> to <paramref name="file"/> whole: under a temporary name first, then renamed, so a crash<br/>
   /// leaves the file as it was or as it is to be. The start after a crash deletes the temporary file, as it deletes a commit's.</summary>
   void WriteWhole(string file, byte[] content)
   {
      var temporaryFile = file + CommitJournal.TemporaryFileExtension;
      _files.CreateFolder(Path.GetDirectoryName(file)!);
      _files.WriteAllBytes(temporaryFile, content);
      CommitJournal.RetriedWhileAnotherProgramHoldsTheFile(() => _files.Move(temporaryFile, file, overwrite: true));
   }

   ///<remarks>A write that writes or deletes a file takes part in the unit of work's transaction as its one durable participant, before<br/>
   /// anything is written, unless the files accept commits that aren't atomic with a database's: see<br/>
   /// <see cref="FilesAsADurableParticipant"/>.</remarks>
   public IPreparedWrite Prepare(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<TaggregateId> toDelete)
   {
      if(toSave.Count == 0 && toDelete.Count == 0) return NothingToWrite.Instance;
      return _theStoresLock.PreparingAWrite(underWay =>
      {
         var write = NewWrite(underWay);
         if(!_isAcceptingNonAtomicCommitsWithADatabase)
            FilesAsADurableParticipant.TakePartIn(Transaction.Current._assert().NotNull(), write, _jsonFiles.Folder);
         Write(write, toSave, toDelete);
         return write;
      });
   }

   ///<summary>Writes the file of each of <paramref name="everything"/> under a temporary name, then commits them as one, through the journal,<br/>
   /// with no transaction: a failure before the journal is written writes nothing, and comes out of this call.</summary>
   public void WriteAll(IReadOnlyList<TaggregateSnapshot> everything) => WriteAll(everything, alsoRecordingTheMove: false);

   void WriteAll(IReadOnlyList<TaggregateSnapshot> everything, bool alsoRecordingTheMove)
   {
      var write = _theStoresLock.PreparingAWrite(underWay =>
      {
         var prepared = NewWrite(underWay);
         Write(prepared, everything, toDelete: []);
         if(alsoRecordingTheMove) prepared.Save(IdOfTheRecordOfTheMove, RecordOfTheMove, MoveFromAnEarlierSerializer.RecordOfTheMove);
         return prepared;
      });
      try
      {
         write.CommitOutsideATransaction();
      }
      finally
      {
         write.Complete();
      }
   }

   PreparedFileWrite NewWrite(StorageLock.WriteUnderWay underWay) => new(_files, _jsonFiles.Folder, _jsonFiles.OwnFolder, _storedFiles, underWay);

   ///<summary>Prepares <paramref name="write"/>: writes the file of each of <paramref name="toSave"/> under a temporary name, and notes<br/>
   /// each of <paramref name="toDelete"/> to delete. Discards what it wrote if any of it fails.</summary>
   void Write(PreparedFileWrite write, IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<TaggregateId> toDelete)
   {
      try
      {
         foreach(var saved in toSave) write.Save(saved.Id.Value, _jsonFiles.Of(saved.TaggregateClass).FileOf(saved.Id), _snapshotJson.Of(saved.TaggregateClass, saved.Snapshot));
         foreach(var deleted in toDelete) write.Delete(deleted.Value);
      }
      catch
      {
         write.Discard();
         throw;
      }
   }

   ///<summary><paramref name="file"/>'s snapshot, <paramref name="cachedSnapshot"/> where the load cache held it unchanged, else read<br/>
   /// from the file as a snapshot of <paramref name="taggregateClass"/>, whose folder it is in, and the taggregate restored from it,<br/>
   /// which tells its id. Whatever fails is rethrown naming the file.</summary>
   ///<remarks>The snapshot tells whether the file is as the store last read or wrote it, and, where it isn't and the store held the<br/>
   /// taggregate, the text read from it, for a reload to compare. It keeps no other text, so a load holds no file's text it needn't.</remarks>
   LoadedFile Load(SnapshotableTaggregateClass taggregateClass, ListedFile file, object? cachedSnapshot)
   {
      try
      {
         var text = cachedSnapshot == null ? _files.ReadAllText(file.FullPath) : null;
         var snapshot = cachedSnapshot
                     ?? _snapshotJson.SnapshotIn(text!, taggregateClass)
                     ?? throw new InvalidDataException("The file holds null.");
         var taggregate = taggregateClass.Restore(snapshot);
         var (isAsLastReadOrWritten, theStoreHeldIt) = _storedFiles.Locked(it => (it.IsAsLastReadOrWritten(taggregate.Id.Value, file), it.Holds(taggregate.Id.Value)));
         return new LoadedFile(file,
                               new TaggregateSnapshot(taggregateClass.Class, taggregate.Id, snapshot)
                               {
                                  RestoredTaggregate = taggregate,
                                  IsUnchangedSinceTheStoreLastReadOrWroteIt = isAsLastReadOrWritten,
                                  TextReadFrom = !isAsLastReadOrWritten && theStoreHeldIt ? text : null
                               });
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't load {file.FullPath} as a {taggregateClass.Class.Name}: {exception.Message}", exception);
      }
   }

   ///<summary>Refuses every load and write from now on, and releases the store's lock, for the next memory image to take, once no write of<br/>
   /// this one can still land: see <see cref="StorageLock"/>.</summary>
   public void Dispose() => _theStoresLock.Dispose();

   sealed class LoadedFile(ListedFile file, TaggregateSnapshot snapshot)
   {
      internal ListedFile File { get; } = file;
      internal TaggregateSnapshot Snapshot { get; } = snapshot;
      internal ITaggregate? Taggregate => Snapshot.RestoredTaggregate;
   }
}
