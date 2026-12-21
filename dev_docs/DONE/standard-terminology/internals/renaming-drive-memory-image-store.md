# Memory image state store terminology

[renaming-drive-memory-image-store](pow:618e8d0b2ab01e6bc14a8cc2b5a52c53) follows the [term sheet](../term-sheet.md).
The store persists taggregates. Its storage is in files or in the domain database's tables.

## Files

| Concept | Previous type | Current type |
|---|---|---|
| Folder and file paths for one taggregate class | `Files.FilesOfAClass` | `Files.TaggregateClassFiles` |
| Single-phase durable participant in the transaction | `Files.FilesAsADurableParticipant` | `Files.DurableFileParticipant` |
| Retries on file contention | `Files.Retried` | `Files.FileOperationRetry` |
| Store lock in the in-memory file system | `FileSystemInMemory.NoLockToRelease` | `InMemoryFileSystem.NoOpStoreLock` |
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

## Composition, storage and the memory image

| Concept | Previous type | Current type |
|---|---|---|
| Storage participating in the unit of work's transaction | `Storage.ITaggregateStorageWritingInTheTransaction` | `Storage.ITransactionalTaggregateStorage` |
| Prepared write with no changes | `Storage.NothingToWrite` | `Storage.EmptyPreparedWrite` |
| Lock purpose, holder description and timeout | `Storage.StorageHeldByAnother` | `Storage.StorageLockDiagnostics` |
| Write that prevents early lock release | `StorageLock.WriteUnderWay` | `StorageLock.ActiveWrite` |
| Lock ownership and active uses | `StorageLock.Holding` | `StorageLock.LockState` |
| Exclusion between units of work and reloads or rewrites | `_private.UnitsOfWorkAndReloadsGate` | `_private.UnitOfWorkAndReloadGate` |
| One reference with its index keys | `Replacement.FiledTaggregate` | `Replacement.IndexEntry` |
| Old and new keys of one taggregate | `TaggregateIndex.Refiling` | `TaggregateIndex.IndexKeyChange` |

- A **storage lock timeout** limits the wait for another memory image. The **active use timeout** limits the wait during disposal.
- **File declarations** associate taggregate classes with folders. **Type mapping requirements** cover classes stored by type id.
- **Serialize** and **deserialize** snapshots. A reload compares the **stored JSON** with the serialized state of the held instance.
- The loading threads **enqueue batches** and process them concurrently. **Submitted batches** record input order.
  The **pending batches** queue contains only unassigned work.
- On reload, **extract keys** and **build the lookup by key** before installing replacement indexes.
  On commit, **prepare index changes** and **install the commit** with those changes.

## Load cache and MemoryPack

`Storage.CachedSnapshotsOfAClass` becomes `Storage.CachedClassSnapshots`. A load looks up each **cached snapshot**
by key and stamp. The **load cache format** reads parts, deserializes snapshots and assembles the cache from
serialized parts. The **snapshot type fingerprint** identifies the field layout, including inherited instance fields
in base-first order. The serialized types `_private.CachedListing` and `_private.LoadCacheHeader` are unchanged.

## Specifications

Specification classes and facts remain sentences. **Stored in files** and **stored in the domain database** describe
the location. **Persists** describes the classes a store supports.

| Previous type | Current type |
|---|---|
| `MemoryImageStateStore.Given_a_memory_image_of_a_store_kept_in_files_holding_its_folder` | `MemoryImageStateStore.Given_a_memory_image_of_a_store_stored_in_files_holding_its_folder` |
| `MemoryImageStateStore.Given_a_memory_image_of_a_store_kept_in_the_domain_database_holding_its_tables` | `MemoryImageStateStore.Given_a_memory_image_of_a_store_stored_in_the_domain_database_holding_its_tables` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_keeping_vocabs_built_with_two_services_of_the_container` | `MemoryImageStateStore.Given_a_memory_image_state_store_persisting_vocabs_built_with_two_services_of_the_container` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_kept_in_files` | `MemoryImageStateStore.Given_a_memory_image_state_store_stored_in_files` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_adds_a_note_tagged_red_and_green` | `MemoryImageStateStore.Given_a_memory_image_state_store_stored_in_files_after_a_unit_of_work_adds_a_note_tagged_red_and_green` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_kept_in_files_holding_2500_vocabs` | `MemoryImageStateStore.Given_a_memory_image_state_store_stored_in_files_holding_2500_vocabs` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_kept_in_files_starting_from_a_MemoryPack_cache` | `MemoryImageStateStore.Given_a_memory_image_state_store_stored_in_files_starting_from_a_MemoryPack_cache` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_kept_in_the_domain_database` | `MemoryImageStateStore.Given_a_memory_image_state_store_stored_in_the_domain_database` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_kept_in_the_domain_database_holding_100_vocabs` | `MemoryImageStateStore.Given_a_memory_image_state_store_stored_in_the_domain_database_holding_100_vocabs` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_kept_in_the_domain_database_starting_from_a_MemoryPack_cache` | `MemoryImageStateStore.Given_a_memory_image_state_store_stored_in_the_domain_database_starting_from_a_MemoryPack_cache` |
| `MemoryImageStateStore.Given_the_tables_of_a_memory_image_state_store_kept_in_the_domain_database_holding_a_vocab` | `MemoryImageStateStore.Given_the_tables_of_a_memory_image_state_store_stored_in_the_domain_database_holding_a_vocab` |
| `MemoryImageStateStore.When_a_memory_image_state_store_kept_in_the_domain_database_keeps_a_class_the_type_map_has_no_TypeId_for` | `MemoryImageStateStore.When_a_memory_image_state_store_stored_in_the_domain_database_persists_a_class_the_type_map_has_no_TypeId_for` |
| `Serialization.Given_a_memory_image_state_store_keeping_shelves_in_the_domain_database` | `Serialization.Given_a_memory_image_state_store_persisting_shelves_in_the_domain_database` |
| `Serialization.Given_a_memory_image_state_store_kept_in_files_after_a_unit_of_work_piles_up_books` | `Serialization.Given_a_memory_image_state_store_stored_in_files_after_a_unit_of_work_piles_up_books` |
| `WithEveryThreadPoolThreadHeld.The_memory_image_state_store_kept_in_tables` | `WithEveryThreadPoolThreadHeld.The_memory_image_state_store_stored_in_tables` |

Nested specifications describe **rejection**, **retrieval** and **preservation** of the file stamp.

| Previous type | Current type |
|---|---|
| `Given_a_memory_image_state_store.when_a_unit_of_work_gets_for_update_a_class_no_store_keeps` | `Given_a_memory_image_state_store.when_a_unit_of_work_gets_for_update_a_class_no_store_persists` |
| `after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder.and_the_vocabs_file_changes_behind_the_stores_keeping_its_length_and_last_write_time` | `after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder.and_the_vocabs_file_changes_behind_the_stores_preserving_its_length_and_last_write_time` |
| `after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder.and_the_vocabs_file_changes_behind_the_stores_keeping_its_length_and_last_write_time_and_a_store_keeping_vocabs_with_tags_starts` | `after_a_store_adds_a_vocab_and_a_second_store_starts_on_the_folder.and_the_vocabs_file_changes_behind_the_stores_preserving_its_length_and_last_write_time_and_a_store_persisting_vocabs_with_tags_starts` |
| `Given_a_memory_image_state_store_stored_in_files_starting_from_a_MemoryPack_cache.composed_to_keep_a_class_whose_snapshot_type_MemoryPack_doesnt_serialize` | `Given_a_memory_image_state_store_stored_in_files_starting_from_a_MemoryPack_cache.composed_to_persist_a_class_whose_snapshot_type_MemoryPack_doesnt_serialize` |
| `on_a_file_system_in_memory.when_FindTaggregate_is_asked_for_the_vocabs_path_and_for_it_in_upper_case` | `on_an_in_memory_file_system.when_FindTaggregate_is_called_with_the_vocabs_path_and_its_upper_case_form` |
| `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_a_power_loss_while_the_store_is_open_tears_its_file_keeping_its_length_and_last_write_time_and_the_next_store_starts` | `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_a_power_loss_while_the_store_is_open_tears_its_file_preserving_its_length_and_last_write_time_and_the_next_store_starts` |
| `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_the_machine_restarts_while_the_store_is_open_after_its_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts` | `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_the_machine_restarts_while_the_store_is_open_after_its_file_changed_preserving_its_length_and_last_write_time_and_the_next_store_starts` |
| `and_the_machine_restarts_while_the_store_is_open_after_its_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts.and_once_it_has_started_its_process_crashes_and_the_file_changes_back_keeping_its_length_and_last_write_time_and_a_store_is_started_again` | `and_the_machine_restarts_while_the_store_is_open_after_its_file_changed_preserving_its_length_and_last_write_time_and_the_next_store_starts.and_once_it_has_started_its_process_crashes_and_the_file_changes_back_preserving_its_length_and_last_write_time_and_a_store_is_started_again` |
| `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_its_process_crashes_after_its_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts` | `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_its_process_crashes_after_its_file_changed_preserving_its_length_and_last_write_time_and_the_next_store_starts` |
| `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_the_store_closes_right_after_its_file_is_written_and_a_power_loss_tears_the_file_keeping_its_length_and_last_write_time_and_the_next_store_starts` | `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_the_store_closes_right_after_its_file_is_written_and_a_power_loss_tears_the_file_preserving_its_length_and_last_write_time_and_the_next_store_starts` |
| `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_the_store_closes_over_a_minute_after_its_file_is_written_and_the_machine_restarts_after_the_file_changed_keeping_its_length_and_last_write_time_and_the_next_store_starts` | `after_a_unit_of_work_adds_a_vocab_and_the_store_reloads_reading_its_file.and_the_store_closes_over_a_minute_after_its_file_is_written_and_the_machine_restarts_after_the_file_changed_preserving_its_length_and_last_write_time_and_the_next_store_starts` |
| `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.when_asked_for_every_taggregate_of_a_class` | `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.when_retrieving_every_taggregate_of_a_class` |
| `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.when_a_unit_of_work_that_added_a_new_vocab_and_deleted_the_stored_one_asks_for_every_vocab` | `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.when_a_unit_of_work_that_added_a_new_vocab_and_deleted_the_stored_one_retrieves_every_vocab` |
| `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.when_a_unit_of_work_on_another_thread_begins_while_the_change_before_a_reload_runs` | `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.when_a_unit_of_work_on_another_thread_starts_while_the_change_before_a_reload_runs` |

For **handover**, the **first image** holds the lock while the **second image** requests it.
The expected **lock holder description** identifies the process.

| Previous type | Current type |
|---|---|
| `MemoryImageStateStore.DisposalDuringAPreparedWrite` | `MemoryImageStateStore.PreparedWriteDisposal` |
| `MemoryImageStateStore.SignalFromAnotherThread` | `MemoryImageStateStore.CrossThreadSignal` |

The specifications distinguish an **expected snapshot** from the **committed instance** and
**expected meanings** from the **indexed vocab ids**. A **write timeout** limits the wait for database work,
and a separate **call return timeout** checks that the asynchronous call returns while the write is blocked.

| Previous type | Current type |
|---|---|
| `Given_a_memory_image_state_store_stored_in_files.ParticipantThatRollsBack` | `Given_a_memory_image_state_store_stored_in_files.RollbackParticipant` |
| `Given_a_memory_image_state_store_stored_in_files.DurableParticipantStandingForADatabase` | `Given_a_memory_image_state_store_stored_in_files.DurableDatabaseParticipant` |
| `Given_a_memory_image_state_store_stored_in_files.ParticipantThatPutsAFileWhereAFolderIs` | `Given_a_memory_image_state_store_stored_in_files.FolderReplacementParticipant` |
| `Given_a_memory_image_state_store_stored_in_files.TheStoresFolder` | `Given_a_memory_image_state_store_stored_in_files.StoreFolder` |

The **file stamp** in recovery specifications is the length and last write time. **Expected snapshot JSON**
is assembled independently of the store. A **batch failure** is the exception propagated to the caller.

| Previous type | Current type |
|---|---|
| `Given_a_memory_image_state_store_whose_deck_tommands_are_navigated_asynchronously.AddACardToTheDeckAfterAnAwait` | `Given_a_memory_image_state_store_whose_deck_tommands_are_navigated_asynchronously.AddDeckCardAfterAwaitTommand` |
| `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.TheFilesFolder` | `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.FileStorageFolder` |
| `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.ParticipantThatRollsBack` | `Given_a_memory_image_state_store_whose_files_hold_a_vocab_and_a_sentence.RollbackParticipant` |
| `when_a_batch_holding_the_tables_throws.FailureOfTheBatch` | `when_a_batch_holding_the_tables_throws.BatchFailureException` |
| `MemoryImageStateStore.TheStoresLockAndOpenMarker` | `MemoryImageStateStore.StoreLockAndMarkerFiles` |

Use **in-memory file system** for the test implementation. **Snapshot JSON reads** and **snapshot writes** count
serialization callbacks. The serialized members of the snapshots retain their original spelling.

| Previous type | Current type |
|---|---|
| `MemoryImageStateStore.MemoryImageStateStoreInTablesTestingRegistrar` | `MemoryImageStateStore.MemoryImageTableStorageTestingRegistrar` |
| `MemoryImageStateStore.VocabSnapshotsReadFromJson` | `MemoryImageStateStore.VocabSnapshotJsonReads` |
| `Given_a_memory_image_state_store_stored_in_json_files_after_a_unit_of_work_adds_a_vocab_and_a_sentence.on_a_file_system_in_memory` | `Given_a_memory_image_state_store_stored_in_json_files_after_a_unit_of_work_adds_a_vocab_and_a_sentence.on_an_in_memory_file_system` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory` | `MemoryImageStateStore.Given_a_memory_image_state_store_whose_files_are_on_an_in_memory_file_system` |
| `MemoryImageStateStore.Given_a_memory_image_state_store_whose_files_are_on_a_file_system_in_memory_starting_from_a_MemoryPack_cache` | `MemoryImageStateStore.Given_a_memory_image_state_store_whose_files_are_on_an_in_memory_file_system_starting_from_a_MemoryPack_cache` |

## Benchmarks

The **small taggregate load** uses ten notes and **JAStudio-style indexes**. Table loads distinguish an
**empty cache**, a **full cache**, a **partially stale cache** and **no cache**. Each benchmark builds a
**store container** and resolves the memory image from it.

| Previous type | Current type |
|---|---|
| `IndexesLikeJAStudios.IVocabReferenceNamingIt` | `JAStudioStyleIndexes.IVocabReferenceText` |
| `IndexesLikeJAStudios.IVocabDerivedFrom` | `JAStudioStyleIndexes.IVocabDerivationSource` |
| `IndexesLikeJAStudios.IVocabKanjiInTheMainForm` | `JAStudioStyleIndexes.IVocabMainFormKanji` |
| `IndexesLikeJAStudios.IVocabKanjiInAnyForm` | `JAStudioStyleIndexes.IVocabAllFormsKanji` |
| `IndexesLikeJAStudios.ISentenceWordMarkedAsMatchedIncorrectly` | `JAStudioStyleIndexes.IIncorrectlyMatchedSentenceWord` |
| `MemoryImageStateStore.IndexesLikeJAStudios` | `MemoryImageStateStore.JAStudioStyleIndexes` |
| `MemoryImageStateStore.LoadingAFewTaggregatesBenchmarks` | `MemoryImageStateStore.SmallTaggregateLoadBenchmarks` |
