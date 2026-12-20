# Memory image state store terminology

[renaming-drive-memory-image-store](pow:618e8d0b2ab01e6bc14a8cc2b5a52c53) follows the [term sheet](../term-sheet.md).
The store persists taggregates. Its storage is in files or in the domain database's tables.

## Files

| Concept | Previous type | Current type |
|---|---|---|
| Folder and file paths for one taggregate class | `Files.FilesOfAClass` | `Files.TaggregateClassFiles` |
| Single-phase durable participant in the transaction | `Files.FilesAsADurableParticipant` | `Files.DurableFileParticipant` |
| Retries on file contention | `Files.Retried` | `Files.FileOperationRetry` |
| Store lock in the in-memory file system | `FileSystemInMemory.NoLockToRelease` | `FileSystemInMemory.NoOpStoreLock` |
| Store folder lock and marker lifetime | `TaggregateFileStorage.HeldFolder` | `TaggregateFileStorage.StoreFolderLock` |

- The **store folder** contains class folders and the **metadata folder**, `.state-store`.
  The latter contains the lock, marker, commit journals, temporary files and load caches.
- **Take the store lock** with a **store lock timeout**. The first successful load writes the open store marker.
  The **file flush grace period** determines whether the marker stays on close.
- **Write the journal** to commit. **Apply the journal** to rename temporary files and delete obsolete files.
  `CommitJournal.Content` and `CommitJournal.Rename` retain their serialized spelling.
- An **active write** holds the lock until completion. A **single-phase commit** decides the transaction.
- A **file stamp** combines length and last write time. The **load cache stamp** encodes them as bytes.
  `StoredFiles.HasMatchingPathAndStamp` checks both the path and the stamp against the previous load or write.

## Tables

| Concept | Previous type | Current type |
|---|---|---|
| Load cache for rows of each taggregate class | `Tables.LoadCacheOfTheRows` | `Tables.RowLoadCache` |
| Prepared write in the unit of work's transaction | `TaggregateTableStorage.WrittenInTheTransaction` | `TaggregateTableStorage.TransactionalRowWrite` |
| Migration of each row's snapshot | `TaggregateTablesMigration.RowRewriting` | `TaggregateTablesMigration.RowRewriter` |

- A **tables lock** protects one **storage location**. A **lock timeout** reports the **database description** and **lock holder**.
  The **ownership generation** identifies the current owner. An **ownership check** rejects stale writes.
- A load uses a **load connection pool** and a **new transaction**. Each SQL layer **processes rows** as it reads them.
  The row load cache uses the taggregate id as the key and the snapshot hash as the stamp.
- SQL commands **prepare an upsert**, **prepare a delete** or **prepare the next batch** for migration.
  These terms describe command construction. The database receives the same SQL.
