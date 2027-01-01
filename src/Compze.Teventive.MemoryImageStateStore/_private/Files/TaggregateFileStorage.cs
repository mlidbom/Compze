using System.Text;
using System.Transactions;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive.MemoryImageStateStore._internal;
using Compze.Teventive.MemoryImageStateStore._private.Storage;
using Compze.Teventive.Taggregates._internal;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>Compze's own storage for a memory image state store: a JSON file for each taggregate, in a folder for each class, each file holding<br/>
/// what Compze's serializer of snapshots (<see cref="TaggregateSnapshotSerializer"/>) makes of the taggregate's snapshot, and the taggregate's<br/>
/// version: see <see cref="TaggregateFileContent"/>. A commit writes all its files or none: see <see cref="CommitJournal"/>.</summary>
///<remarks>Composed with <see cref="MemoryImageStateStoreBuilder.StoreInJsonFiles"/>.<br/>
/// Where each file is, is <see cref="TaggregateJsonFiles"/>. The store's own files, the journals, the temporary files and the caches<br/>
/// of a load cache (<see cref="ILoadCacheFormat"/>), are in <see cref="TaggregateJsonFiles.MetadataFolderName"/> under the store's folder, on<br/>
/// the same volume as the taggregates' files, so renaming a temporary file moves no data.</remarks>
///<remarks>One memory image at a time uses a store's files: the first load takes the store's lock in its own folder<br/>
/// (<see cref="IFileSystem.TryTakeStoreLock"/>), and the storage holds it until disposed, with a <see cref="StorageLock"/>. So no other<br/>
/// process's store, nor another container's in this process, finishes a commit as a crash's, nor writes over the files, while this one uses<br/>
/// them, nor this one over theirs once it is disposed.</remarks>
sealed class TaggregateFileStorage : ITaggregateStorage
{
   const string LoadCacheExtension = ".load-cache";

   readonly TaggregateJsonFiles _jsonFiles;
   readonly ILoadCacheFormat? _loadCache;
   readonly IFileSystem _files;
   readonly LoadingThreads _loadingThreads;
   readonly bool _allowNonAtomicCommitsWithDatabase;
   readonly WaitTimeout _storeLockTimeout;
   readonly IThreadShared<StoredFiles> _storedFiles = IThreadShared.New(new StoredFiles());
   readonly OpenStoreMarker _openStoreMarker;
   readonly StorageLock _storeLock;

   ///<summary>The storage of the files <paramref name="jsonFiles"/> describes, on <paramref name="files"/>:<br/>
   /// the disk, or an in-memory file system for specifications. <paramref name="allowNonAtomicCommitsWithDatabase"/>: as<br/>
   /// <see cref="TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase"/> declares. The first load waits at most<br/>
   /// <paramref name="storeLockTimeout"/> for another memory image to release them. Each load reads, deserializes and restores on<br/>
   /// <paramref name="loadingThreads"/>.</summary>
   internal TaggregateFileStorage(TaggregateJsonFiles jsonFiles, ILoadCacheFormat? loadCache, IFileSystem files, bool allowNonAtomicCommitsWithDatabase, WaitTimeout storeLockTimeout, LoadingThreads loadingThreads)
   {
      _jsonFiles = jsonFiles;
      _files = files;
      _loadingThreads = loadingThreads;
      _allowNonAtomicCommitsWithDatabase = allowNonAtomicCommitsWithDatabase;
      _storeLockTimeout = storeLockTimeout;
      _loadCache = loadCache;
      _openStoreMarker = new OpenStoreMarker(files, jsonFiles.MetadataFolder);
      _storeLock = new StorageLock(_jsonFiles.Folder, take: TakeStoreLock);
   }

   ///<summary>Takes the store's lock, at the first load, then finishes any commit a crash interrupted, and loads every file of every class:<br/>
   /// from the load cache where it holds the file unchanged, by reading the file otherwise. Each class's files are loaded, and restored, on<br/>
   /// the loading threads. Every file is read, the cache aside, when the store before this one never closed and the machine has started<br/>
   /// since: see <see cref="OpenStoreMarker"/>. Once every file is loaded, writes the marker that this store is open, at its first load to<br/>
   /// get that far.</summary>
   ///<remarks>The lock comes first: it is what makes every journal and temporary file in the store's metadata folder a crash's leftovers, since no<br/>
   /// other memory image can be preparing or carrying out a commit there.</remarks>
   public IReadOnlyList<TaggregateSnapshot> LoadAll() => _storeLock.RunLoad<IReadOnlyList<TaggregateSnapshot>>(() =>
   {
      var hasPotentiallyTornFiles = _openStoreMarker.IsFromPreviousBoot;
      CommitJournal.FinishInterruptedCommits(_files, _jsonFiles.Folder, _jsonFiles.MetadataFolder);
      var previousFiles = _storedFiles.Locked(it => it.Copy());
      var loaded = _jsonFiles.Classes.SelectMany(files => LoadClassFiles(files, previousFiles, discardLoadCache: hasPotentiallyTornFiles)).ToList();
      _openStoreMarker.WriteAfterInitialLoad();
      //bug: This records the files as read before the store has installed what they hold. TaggregateStorages.AssertNoSharedIds, or an
      //   index's key function in TaggregateMemoryImageStateStore.Install, can still make the reload fail. The next reload then considers
      //   each file that changed before the failed one unchanged, so StorageChanges.Changed omits its taggregate, although the store
      //   does install its new state. Record the files only once the store has installed what was loaded.
      _storedFiles.Locked(it => it.ReplaceWith(loaded.Select(load => (load.Taggregate!.Id.Value, load.File))));
      return [..loaded.Select(it => it.Snapshot)];
   });

   ///<summary>Takes the store's lock in its own folder, for the first load, waiting at most as long as declared for another memory image to<br/>
   /// release it, or throws a timeout exception identifying the lock holder. Releasing the lock first deletes the marker that this store is open, unless a file<br/>
   /// it holds may not be on the disk yet.</summary>
   IAsyncDisposable TakeStoreLock()
   {
      var storeLock = _files.TryTakeStoreLock(_jsonFiles.MetadataFolder, StorageLockDiagnostics.GetLockPurpose(_jsonFiles.Folder), _storeLockTimeout)
                 ?? throw StorageLockDiagnostics.CreateLockTimeoutException(_jsonFiles.Folder, _files.FindStoreLockHolder(_jsonFiles.MetadataFolder), _storeLockTimeout);
      return new StoreFolderLock(storeLock, _openStoreMarker, _storedFiles);
   }

   sealed class StoreFolderLock(IDisposable storeLock, OpenStoreMarker marker, IThreadShared<StoredFiles> storedFiles) : IAsyncDisposable
   {
      readonly IDisposable _lock = storeLock;
      readonly OpenStoreMarker _marker = marker;
      readonly IThreadShared<StoredFiles> _storedFiles = storedFiles;

      public ValueTask DisposeAsync()
      {
         try
         {
            _marker.DeleteOnCloseIfFlushGracePeriodElapsed(_storedFiles);
         }
         finally
         {
            _lock.Dispose();
         }
         return ValueTask.CompletedTask;
      }
   }

   public IReadOnlySet<Type> TaggregateClasses => _jsonFiles.Snapshots.TaggregateClasses;

   ///<summary>Whether <paramref name="loaded"/> holds the state <paramref name="heldSnapshot"/> holds, as the files hold state: see<br/>
   /// <see cref="SnapshotJson.HasSameState"/>.</summary>
   public bool HasSameState(TaggregateSnapshot loaded, object heldSnapshot) => _jsonFiles.Snapshots.HasSameState(loaded, heldSnapshot);

   ///<summary>Loads every file of <paramref name="files"/>' class, on the loading threads: those the load cache holds unchanged from it, and<br/>
   /// every other by reading it, after deleting the cache unread if <paramref name="discardLoadCache"/>. <paramref name="previousFiles"/><br/>
   /// is what the store last read or wrote of each. Then writes the cache anew if it no longer holds.</summary>
   IReadOnlyList<LoadedFile> LoadClassFiles(TaggregateClassFiles files, StoredFiles previousFiles, bool discardLoadCache)
   {
      var taggregateClass = _jsonFiles.Snapshots.GetDeclaredClass(files.TaggregateClass);
      var listed = files.GetFiles(_files);
      if(_loadCache == null) return _loadingThreads.Map(listed, LoadingThreads.TaggregatesPerBatch, file => Load(taggregateClass, file, cachedSnapshot: null, previousFiles));

      var cacheFile = GetLoadCachePath(files);
      if(discardLoadCache) FileOperationRetry.RetryOnFileContention(() => _files.Delete(cacheFile));
      var cached = OpenLoadCache(cacheFile, taggregateClass);
      var loaded = _loadingThreads.Map(listed, LoadingThreads.TaggregatesPerBatch, file => Load(taggregateClass, file, cached.FindSnapshot(file.RelativePath, FileStamp.FromFile(file).ToLoadCacheStamp()), previousFiles));
      if(cached.GetUpdatedContent(loaded, it => it.IsFromLoadCache, it => it.CachedSnapshot) is {} content) WriteAtomically(cacheFile, content);
      return loaded;
   }

   ///<summary>What the load cache holds of <paramref name="taggregateClass"/>, its parts read on the loading threads. Whatever fails is<br/>
   /// rethrown naming <paramref name="cacheFile"/>, and saying to delete it.</summary>
   CachedClassSnapshots OpenLoadCache(string cacheFile, SnapshotableTaggregateClass taggregateClass)
   {
      try
      {
         return CachedClassSnapshots.FromContent(_files.FileExists(cacheFile) ? _files.ReadAllBytes(cacheFile) : null, _loadCache!, taggregateClass.SnapshotType, _loadingThreads);
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't read its load cache {cacheFile}: {exception.Message} Delete it, and the store starts by reading every file.", exception);
      }
   }

   ///<summary>The load cache file for <paramref name="files"/>' class in the store's metadata folder, named by the class's folder.</summary>
   string GetLoadCachePath(TaggregateClassFiles files) =>
      Path.Combine(_jsonFiles.MetadataFolder, Uri.EscapeDataString(files.RelativeFolder.Replace(Path.DirectorySeparatorChar, '/')) + LoadCacheExtension);

   ///<summary>Writes <paramref name="content"/> to <paramref name="file"/> whole: under a temporary name first, then renamed, so a crash<br/>
   /// leaves the file as it was or as it is to be. The start after a crash deletes the temporary file, as it deletes a commit's.</summary>
   void WriteAtomically(string file, byte[] content)
   {
      var temporaryFile = file + CommitJournal.TemporaryFileExtension;
      _files.CreateFolder(Path.GetDirectoryName(file)!);
      _files.WriteAllBytes(temporaryFile, content);
      FileOperationRetry.RetryOnFileContention(() => _files.Move(temporaryFile, file, overwrite: true));
   }

   ///<remarks>A write that writes or deletes a file takes part in the unit of work's transaction as its one durable participant, before<br/>
   /// anything is written, unless the files accept commits that aren't atomic with a database's: see<br/>
   /// <see cref="DurableFileParticipant"/>.</remarks>
   public IPreparedWrite Prepare(IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete)
   {
      if(toSave.Count == 0 && toDelete.Count == 0) return EmptyPreparedWrite.Instance;
      return _storeLock.PrepareWrite(activeWrite =>
      {
         var write = CreateWrite(activeWrite);
         if(!_allowNonAtomicCommitsWithDatabase)
            DurableFileParticipant.Enlist(Transaction.Current._assert().NotNull(), write, _jsonFiles.Folder);
         Write(write, toSave, toDelete);
         return write;
      });
   }

   ///<summary>Writes the file of each of <paramref name="everything"/> under a temporary name, then commits them as one, through the journal,<br/>
   /// with no transaction: a failure before the journal is written writes nothing, and comes out of this call.</summary>
   public void WriteAll(IReadOnlyList<TaggregateSnapshot> everything)
   {
      var write = _storeLock.PrepareWrite(activeWrite =>
      {
         var prepared = CreateWrite(activeWrite);
         Write(prepared, everything, toDelete: []);
         return prepared;
      });
      try
      {
         write.CommitWithoutTransaction();
      }
      finally
      {
         write.Complete();
      }
   }

   PreparedFileWrite CreateWrite(StorageLock.ActiveWrite activeWrite) => new(_files, _jsonFiles.Folder, _jsonFiles.MetadataFolder, _storedFiles, activeWrite);

   ///<summary>Prepares <paramref name="write"/>: writes the file of each of <paramref name="toSave"/> under a temporary name, and notes<br/>
   /// each of <paramref name="toDelete"/> to delete. Discards what it wrote if any of it fails.</summary>
   void Write(PreparedFileWrite write, IReadOnlyList<TaggregateSnapshot> toSave, IReadOnlyList<EntityId> toDelete)
   {
      try
      {
         foreach(var saved in toSave) write.Save(saved.Id.Value, _jsonFiles.GetClassFiles(saved.TaggregateClass).GetPath(saved.Id), _jsonFiles.Serialize(saved));
         foreach(var deleted in toDelete) write.Delete(deleted.Value);
      }
      catch
      {
         write.Discard();
         throw;
      }
   }

   ///<summary><paramref name="file"/>'s snapshot and version, and the taggregate restored from them: from <paramref name="cachedSnapshot"/>, where the<br/>
   /// load cache held the file unchanged, else from the file, as a snapshot of <paramref name="taggregateClass"/>, whose folder it is in.<br/>
   /// Whatever fails is rethrown naming the file. Called on the loading threads.</summary>
   ///<remarks>The snapshot indicates whether the file is as the store last read or wrote it, by <paramref name="previousFiles"/>.</remarks>
   LoadedFile Load(SnapshotableTaggregateClass taggregateClass, ListedFile file, CachedSnapshot? cachedSnapshot, StoredFiles previousFiles)
   {
      try
      {
         return cachedSnapshot == null
                   ? ReadFile(taggregateClass, file, previousFiles)
                   : RestoreCachedFile(taggregateClass, file, cachedSnapshot, previousFiles);
      }
      catch(Exception exception)
      {
         throw new InvalidOperationException($"The memory image state store can't load {file.FullPath} as a {taggregateClass.Class.Name}: {exception.Message}", exception);
      }
   }

   ///<summary><paramref name="file"/>, with the snapshot and version read from it, and the taggregate restored from them, whose id the snapshot<br/>
   /// supplies.</summary>
   ///<remarks>The snapshot has the text read from the file, for a reload to compare, only where the file isn't as the store last read or wrote<br/>
   /// it, and the store held the taggregate: so a load holds no file's text it needn't.</remarks>
   LoadedFile ReadFile(SnapshotableTaggregateClass taggregateClass, ListedFile file, StoredFiles previousFiles)
   {
      var content = TaggregateFileContent.Parse(_files.ReadAllBytes(file.FullPath));
      var snapshot = _jsonFiles.DeserializeSnapshot(content, taggregateClass);
      var taggregate = taggregateClass.Restore(content.Version, snapshot);
      var hasMatchingPathAndStamp = previousFiles.HasMatchingPathAndStamp(taggregate.Id.Value, file);
      var hasPreviousFile = previousFiles.HasFile(taggregate.Id.Value);
      return new LoadedFile(file,
                            isFromLoadCache: false,
                            new TaggregateSnapshot(taggregateClass.Class, taggregate.Id, taggregate.Version, snapshot)
                            {
                               RestoredTaggregate = taggregate,
                               IsUnchangedSinceLastReadOrWrite = hasMatchingPathAndStamp,
                               StoredJson = hasPreviousFile && !hasMatchingPathAndStamp ? Encoding.UTF8.GetString(content.SnapshotJson.Span) : null
                            });
   }

   ///<summary><paramref name="file"/>, with the snapshot and version <paramref name="cachedSnapshot"/> holds of it, and the taggregate restored from<br/>
   /// them.</summary>
   static LoadedFile RestoreCachedFile(SnapshotableTaggregateClass taggregateClass, ListedFile file, CachedSnapshot cachedSnapshot, StoredFiles previousFiles)
   {
      var taggregate = taggregateClass.Restore(cachedSnapshot.Version, cachedSnapshot.Snapshot);
      return new LoadedFile(file,
                            isFromLoadCache: true,
                            new TaggregateSnapshot(taggregateClass.Class, taggregate.Id, taggregate.Version, cachedSnapshot.Snapshot)
                            {
                               RestoredTaggregate = taggregate,
                               IsUnchangedSinceLastReadOrWrite = previousFiles.HasMatchingPathAndStamp(taggregate.Id.Value, file)
                            });
   }

   ///<summary>Rejects every load and write from now on, and releases the store's lock, for the next memory image to take, once no write of<br/>
   /// this one can still land: see <see cref="StorageLock"/>.</summary>
   public ValueTask DisposeAsync() => _storeLock.DisposeAsync();

   ///<summary>A file a load found, the snapshot it holds, and the taggregate restored from it.</summary>
   sealed class LoadedFile
   {
      internal LoadedFile(ListedFile file, bool isFromLoadCache, TaggregateSnapshot snapshot)
      {
         File = file;
         IsFromLoadCache = isFromLoadCache;
         Snapshot = snapshot;
      }

      internal ListedFile File { get; }

      ///<summary>Whether the load took the snapshot from the load cache, not from the file.</summary>
      internal bool IsFromLoadCache { get; }

      internal TaggregateSnapshot Snapshot { get; }

      internal ITaggregate? Taggregate => Snapshot.RestoredTaggregate;

      ///<summary>The snapshot as the load cache is to hold it: by the file's path relative to its class's folder, stamped with the file's<br/>
      /// length and last write time.</summary>
      internal CachedSnapshot CachedSnapshot => new(File.RelativePath, FileStamp.FromFile(File).ToLoadCacheStamp(), Snapshot.Version, Snapshot.Snapshot);
   }
}
