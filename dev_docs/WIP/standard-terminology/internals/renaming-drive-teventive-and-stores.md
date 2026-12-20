# Teventive, the tevent store, DocumentDb and supporting libraries

The internal terms for [renaming-drive-teventive-and-stores](pow:3d63a08e3dcc3f67400939f503bcafbe)
follow the [term sheet](../term-sheet.md).

## Tevent store

| Previous type | Current type | Responsibility |
|---|---|---|
| `TeventTableMigration.NothingHeld` | `TeventTableMigration.NoOpStoreLock` | Represents exclusive use when no lock is needed |
| `TeventTableMigration.TeventRewriting` | `TeventTableMigration.TeventRewriter` | Rewrites and verifies a stored tevent |
| `_private.AssertMigrationsAreIdempotentTeventModifier` | `_private.MigrationIdempotenceValidator` | Rejects any modification on a second migration pass |
| `CompleteTeventStoreStreamMutator.OnlySerializeVersionsMutator` | `CompleteTeventStoreStreamMutator.TaggregateVersionAssigner` | Assigns successive versions per taggregate in a stream without migrations |
| `CompleteTeventStoreStreamMutator.RealMutator` | `CompleteTeventStoreStreamMutator.TeventMigrationMutator` | Applies migrations to a stream |

- The store **persists** a taggregate as its history. A read **restores** the instance from that history.
  A unit of work **holds** the instance and **subscribes** to its tevent stream.
- A creation tevent identifies a **declared class**. A **distinctive tevent interface** distinguishes the
  histories of that class from those of every other declared class.
- A read **updates the cached history** with rows after the last inserted version. Persisted migrations can
  invalidate that history. An append uses the **history before append** from the transaction.
- **Configure** a history or taggregate lock command. **Take** a taggregate lock. A **batch row count**
  determines whether to read another batch. A **read order** has precision and scale.
- The **effective tevent filter** selects the rows a migration reads. The serializer **requires tevent type
  mappings** and **ignores properties stored in SQL columns**.
