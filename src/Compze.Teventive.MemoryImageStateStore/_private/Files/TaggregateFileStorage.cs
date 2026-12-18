using System.Text;
using System.Transactions;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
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
/// of a load cache (<see cref="ILoadCacheFormat"/>), are in <see cref="TaggregateJsonFiles.OwnFolderName"/> under the store's folder, on<br/>
/// the same volume as the taggregates' files, so renaming a temporary file moves no data.</remarks>
///<remarks>One memory image at a time uses a store's files: the first load takes the store's lock in its own folder<br/>
/// (<see cref="IFileSystem.TryTakeTheStoresLock"/>), and the storage holds it until disposed, with a <see cref="StorageLock"/>. So no other<br/>
/// process's store, nor another container's in this process, finishes a commit as a crash's, nor writes over the files, while this one uses<br/>
/// them, nor this one over theirs once it is disposed.</remarks>
sealed class TaggregateFileStorage : ITaggregateStorage
{
   const string LoadCacheExtension = ".load-cache";

   readonly TaggregateJsonFiles _jsonFiles;
   readonly ILoadCacheFormat? _loadCache;
   readonly IFileSystem _files;
   readonly LoadingThreads _loadingThreads;
   readonly bool _isAcceptingNonAtomicCommitsWithADatabase;
   readonly WaitTimeout _waitForTheFiles;
   readonly IThreadShared<StoredFiles> _storedFiles = IThreadShared.New(new StoredFiles());
   readonly OpenStoreMarker _openStoreMarker;
   readonly StorageLock _theStoresLock;

   ///<summary>The storage of the files <paramref name="jsonFiles"/> describes, on <paramref name="files"/>:<br/>
   /// the disk, or a file system in memory for specifications. <paramref name="isAcceptingNonAtomicCommitsWithADatabase"/>: as<br/>
   /// <see cref="TaggregateFilesBuilder.AcceptingNonAtomicCommitsWithADatabase"/> declares. The first load waits at most<br/>
   /// <paramref name="waitForTheFiles"/> for another memory image to release them. Each load reads, deserializes and restores on<br/>
   /// <paramref name="loadingThreads"/>.</summary>
   internal TaggregateFileStorage(TaggregateJsonFiles jsonFiles, ILoadCacheFormat? loadCache, IFileSystem files, bool isAcceptingNonAtomicCommitsWithADatabase, WaitTimeout waitForTheFiles, LoadingThreads loadingThreads)
   {
      _jsonFiles = jsonFiles;
      _files = files;
      _loadingThreads = loadingThreads;
      _isAcceptingNonAtomicCommitsWithADatabase = isAcceptingNonAtomicCommitsWithADatabase;
      _waitForTheFiles = waitForTheFiles;
      _loadCache = loadCache;
      _openStoreMarker = new OpenStoreMarker(files, jsonFiles.OwnFolder);
      _theStoresLock = new StorageLock(_jsonFiles.Folder, take: TakeTheStoresLock);
   }

   ///<summary>Takes the store's lock, at the first load, then finishes any commit a crash interrupted, and loads every file of every class:<br/>
   /// from the load cache where it holds the file unchanged, by reading the file otherwise. Each class's files are loaded, and restored, on<br/>
   /// the loading threads. Every file is read, the cache aside, when the store before this one never closed and the machine has started<br/>
   /// since: see <see cref="OpenStoreMarker"/>. Once every file is loaded, writes the marker that this store is open, at its first load to<br/>
   /// get that far.</summary>
   ///<remarks>The lock comes first: it is what makes every journal and temporary file in the store's own folder a crash's leftovers, since no<br/>
   /// other memory image can be preparing or carrying out a commit there.</remarks>
   public IReadOnlyList<TaggregateSnapshot> LoadAll() => _theStoresLock.WhileLoading<IReadOnlyList<TaggregateSnapshot>>(() =>
   {
      var mayAFileBeTorn = _openStoreMarker.IsLeftFromBeforeTheMachineLastStarted;
      CommitJournal.FinishInterruptedCommits(_files, _jsonFiles.Folder, _jsonFiles.OwnFolder);
      var storedBefore = _storedFiles.Locked(it => it.Copy());
      var loaded = _jsonFiles.Classes.SelectMany(files => LoadTheFilesOf(files, storedBefore, discardingTheLoadCache: mayAFileBeTorn)).ToList();
      _openStoreMarker.WriteOnceEveryFileIsLoaded();
      _storedFiles.Locked(it => it.ReplaceWith(loaded.Select(load => (load.Taggregate!.Id.Value, load.File))));
      return [..loaded.Select(it => it.Snapshot)];
   });

   ///<summary>Takes the store's lock in its own folder, for the first load, waiting at most as long as declared for another memory image to<br/>
   /// release it, or throws that memory image's refusal. Releasing the lock first deletes the marker that this store is open, unless a file<br/>
   /// it holds may not be on the disk yet.</summary>
   IAsyncDisposable TakeTheStoresLock()
   {
      var theLock = _files.TryTakeTheStoresLock(_jsonFiles.OwnFolder, StorageHeldByAnother.PurposeOfTheLock(_jsonFiles.Folder), _waitForTheFiles)
                 ?? throw StorageHeldByAnother.Refusal(_jsonFiles.Folder, _files.HolderOfTheStoresLock(_jsonFiles.OwnFolder), _waitForTheFiles);
      return new HeldFolder(theLock, _openStoreMarker, _storedFiles);
   }

   sealed class HeldFolder(IDisposable theLock, OpenStoreMarker marker, IThreadShared<StoredFiles> storedFiles) : IAsyncDisposable
   {
      readonly IDisposable _lock = theLock;
      readonly OpenStoreMarker _marker = marker;
      readonly IThreadShared<StoredFiles> _storedFiles = storedFiles;

      public ValueTask DisposeAsync()
      {
         try
         {
            _marker.DeleteAsTheStoreClosesUnlessAFileMayNotYetBeOnTheDisk(_storedFiles);
         }
         finally
         {
            _lock.Dispose();
         }
         return ValueTask.CompletedTask;
      }
   }

   ///<summary>Whether <paramref name="loaded"/> holds the state <paramref name="heldSnapshot"/> holds, as the files hold state: see<br/>
   /// <see cref="SnapshotJson.HoldTheSameState"/>.</summary>
   public bool HoldTheSameState(TaggregateSnapshot loaded, object heldSnapshot) => _jsonFiles.Snapshots.HoldTheSameState(loaded, heldSnapshot);

   ///<summary>Loads every file of <paramref name="files"/>' class, on the loading threads: those the load cache holds unchanged from it, and<br/>
   /// every other by reading it, after deleting the cache unread if <paramref name="discardingTheLoadCache"/>. <paramref name="storedBefore"/><br/>
   /// is what the store last read or wrote of each. Then writes the cache anew if it no longer holds.</summary>
   IReadOnlyList<LoadedFile> LoadTheFilesOf(FilesOfAClass files, StoredFiles storedBefore, bool discardingTheLoadCache)
   {
      var taggregateClass = _jsonFiles.Snapshots.DeclaredClass(files.TaggregateClass);
      var listed = files.Files(_files);
      if(_loadCache == null) return _loadingThreads.Each(listed, LoadingThreads.TaggregatesPerBatch, file => Load(taggregateClass, file, cachedSnapshot: null, storedBefore));

      var cacheFile = LoadCacheFileOf(files);
      if(discardingTheLoadCache) Retried.WhileAnotherProgramHoldsTheFile(() => _files.Delete(cacheFile));
      var cached = OpenTheLoadCache(cacheFile, taggregateClass);
      var loaded = _loadingThreads.Each(listed, LoadingThreads.TaggregatesPerBatch, file => Load(taggregateClass, file, cached.SnapshotOf(file.RelativePath, FileStamp.Of(file).AsALoadCacheStamp()), storedBefore));
      if(cached.ContentAfter(loaded, it => it.IsFromTheLoadCache, it => it.AsCached) is {} content) WriteWhole(cacheFile, content);
      return loaded;
   }

   ///<summary>What the load cache holds of <paramref name="taggregateClass"/>, its parts read on the loading threads. Whatever fails is<br/>
   /// rethrown naming <paramref name="cacheFile"/>, and saying to delete it.</summary>
   CachedSnapshotsOfAClass OpenTheLoadCache(string cacheFile, SnapshotableTaggregateClass taggregateClass)
   {
      try
      {
         return CachedSnapshotsOfAClass.In(_files.FileExists(cacheFile) ? _files.ReadAllBytes(cacheFile) : null, _loadCache!, taggregateClass.SnapshotType, _loadingThreads);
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
      Retried.WhileAnotherProgramHoldsTheFile(() => _files.Move(temporaryFile, file, overwrite: true));
   }

   ///<remarks>A write that writes or deletes a file takes part in the unit of work's transaction as its one durable participant, before<br/>
   /// anything is written, unless the files accept commits that aren't atomic with a database's: see<br/>
   /// <see cref="FilesAsADurableParticipant"/>.</remarks>
   public IPreparedWrite Prepare(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete)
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
   public void WriteAll(IReadOnlyList<TaggregateSnapshot> everything)
   {
      var write = _theStoresLock.PreparingAWrite(underWay =>
      {
         var prepared = NewWrite(underWay);
         Write(prepared, everything, toDelete: []);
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
   void Write(PreparedFileWrite write, IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete)
   {
      try
      {
         foreach(var saved in toSave) write.Save(saved.Id.Value, _jsonFiles.Of(saved.TaggregateClass).FileOf(saved.Id), _jsonFiles.Snapshots.Utf8Of(saved.TaggregateClass, saved.Snapshot));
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
   /// which tells its id. Whatever fails is rethrown naming the file. Called on the loading threads.</summary>
   ///<remarks>The snapshot tells whether the file is as the store last read or wrote it, by <paramref name="storedBefore"/>, and, where it<br/>
   /// isn't and the store held the taggregate, the text read from it, for a reload to compare. It keeps no other text, so a load holds no<br/>
   /// file's text it needn't.</remarks>
   LoadedFile Load(SnapshotableTaggregateClass taggregateClass, ListedFile file, object? cachedSnapshot, StoredFiles storedBefore)
   {
      try
      {
         var content = cachedSnapshot == null ? _files.ReadAllBytes(file.FullPath) : null;
         var snapshot = cachedSnapshot ?? _jsonFiles.Snapshots.SnapshotInFile(content!, taggregateClass);
         var taggregate = taggregateClass.Restore(snapshot);
         var isAsLastReadOrWritten = storedBefore.IsAsLastReadOrWritten(taggregate.Id.Value, file);
         var theStoreHeldIt = storedBefore.Holds(taggregate.Id.Value);
         return new LoadedFile(file,
                               isFromTheLoadCache: cachedSnapshot != null,
                               new TaggregateSnapshot(taggregateClass.Class, taggregate.Id, snapshot)
                               {
                                  RestoredTaggregate = taggregate,
                                  IsUnchangedSinceTheStoreLastReadOrWroteIt = isAsLastReadOrWritten,
                                  TextReadFrom = !isAsLastReadOrWritten && theStoreHeldIt && content != null ? Encoding.UTF8.GetString(SnapshotJson.Utf8JsonIn(content)) : null
                               });
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't load {file.FullPath} as a {taggregateClass.Class.Name}: {exception.Message}", exception);
      }
   }

   ///<summary>Refuses every load and write from now on, and releases the store's lock, for the next memory image to take, once no write of<br/>
   /// this one can still land: see <see cref="StorageLock"/>.</summary>
   public ValueTask DisposeAsync() => _theStoresLock.DisposeAsync();

   ///<summary>A file a load found, the snapshot it holds, and the taggregate restored from it.</summary>
   sealed class LoadedFile
   {
      internal LoadedFile(ListedFile file, bool isFromTheLoadCache, TaggregateSnapshot snapshot)
      {
         File = file;
         IsFromTheLoadCache = isFromTheLoadCache;
         Snapshot = snapshot;
      }

      internal ListedFile File { get; }

      ///<summary>Whether the load took the snapshot from the load cache, not from the file.</summary>
      internal bool IsFromTheLoadCache { get; }

      internal TaggregateSnapshot Snapshot { get; }

      internal ITaggregate? Taggregate => Snapshot.RestoredTaggregate;

      ///<summary>The snapshot as the load cache is to hold it: by the file's path relative to its class's folder, stamped with the file's<br/>
      /// length and last write time.</summary>
      internal CachedSnapshot AsCached => new(File.RelativePath, FileStamp.Of(File).AsALoadCacheStamp(), Snapshot.Snapshot);
   }
}
