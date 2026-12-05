# Persisted type identity — storage design

How the SQL layer represents a .NET type as a small, durable, database-local `int` — stable across
reclassification (stable ↔ mapped) and renaming — and keeps a full, durable history of every fully-qualified
name each type has ever had, with the current name clearly marked.

Status: **implemented across all SQL engines** (SQL Server, PostgreSQL, MySQL, SQLite). Indexing strategy A
(below) is in use.

## Core idea: identity is separate from spelling

A type's persisted canonical string changes over its lifetime: a leaf takes a GUID form (`"<guid>, 0"`) when
its assembly is mapped and a name form (`"Namespace.Type, Assembly"`) when it is stable, and a stable name
form changes again if the type is renamed. So one conceptual type accumulates **several** spellings over the
life of the data.

Identity is therefore a separate thing from spelling. A conceptual type gets one database-local `int` that
never changes; every spelling it has ever been persisted as points back at that one `int`. Storage rows
reference the `int`, so a type-filtered query matches rows written under *any* of
the type's spellings, and a row written under an earlier spelling resolves through the shared id to the
type's current form — historical data is readable without rewriting it.

## Schema

```
TypeIds      ( Id            <int identity PK>,
               CurrentName    <unicode> )                 -- the type's fully-qualified name, right now

TypeStrings  ( TypeString     <unicode, UNINDEXED, any length>,
               TypeId         <FK -> TypeIds.Id>,
               FirstSeenUtc    <datetime> )               -- every persisted $type spelling -> its concept

TypeNames    ( TypeId        <FK -> TypeIds.Id>,
               Seq            <int>,                       -- 1..N within a type; ordering
               FullyQualifiedName  <unicode>,
               FirstSeenUtc   <datetime> )                -- append-only history of names
```

- **`TypeIds.Id`** is a 4-byte `int` — the database-local reference. It is what every storage row holds, so
  every referencing column is a plain `int`: `Tevent.TeventType`, `Store.ValueTypeId`, inbox/outbox `TypeId`.
- **`TypeStrings.TypeString`** is the persisted `$type` value (a GUID form for mapped types, a name form for
  stable types). Storage rows refer to the integer id. The interner looks up spellings by value on a cache
  miss. SQL Server and MySQL use binary collations and compare byte lengths so case, accents and trailing
  spaces distinguish spellings, including in tables created with older collations. Its
  `FirstSeenUtc` records when the type first appeared in this spelling form — i.e. when a classification
  change (stable ↔ mapped) took effect, which the name history does not capture when that change involves no
  rename.
- **`TypeIds.CurrentName`** is the denormalized current fully-qualified name, so the identity table is
  self-describing: *id 7 is `MyApp.Sales.PurchaseOrder`* in one row read.
- **`TypeNames`** is the append-only trail of every name the type has been known by; the current name is the
  highest `Seq` (and is mirrored in `CurrentName`). For a mapped type, whose persisted spelling is a
  rename-invariant GUID, this is where renames are recorded — including for constructed generics, whose
  resolved name changes even when their GUID-bearing spelling does not.

## In-memory model

Each process builds, once on first use, from a full load of `TypeIds` + `TypeStrings`:

- `int -> Type` for resolution, and `Type -> int` for interning.

Both are produced by resolving each `TypeStrings` spelling to a `Type` and collapsing by `TypeId`: every
spelling of one concept resolves to the same `Type`, folding into a single entry. Stable spellings resolve by
name ([StableLeafTypeIdentifier.cs:12-14](../../src/Compze.TypeIdentifiers/StableLeafTypeIdentifier.cs#L12-L14)); mapped spellings resolve by GUID
([MappedTypeIdentifier.cs:14](../../src/Compze.TypeIdentifiers/MappedTypeIdentifier.cs#L14)). A spelling that no longer resolves is skipped (see
*Deleted and unresolvable types*).

At runtime, interning and resolution are normally cache hits. Only a **durably recorded current spelling** can
answer a subsequent write from memory. Reading a type by an older spelling does not establish that its current
spelling has been linked.

On a type-filtered read, `InternedIdsOf` returns the known set of ids from memory. A miss reloads the
ids and spellings for all types. A lookup by an unknown stored id also refreshes this cache. If an older
deployment first stores a retired class under a new id, a cached bulk filter can miss it until a reload
or restart. A never-stored type misses on every bulk lookup. `LoadedInternedIdsOf` returns only what is
already in memory, even on first use. A document lookup by key reads the actual type ids at that key and
only the payloads of known matches. If it discovers a match, it rereads the key for that payload.
Document mutations check
for unexpected ids in the SQL statement and resolve them before retrying.

On a write, after checking the current spelling again under the write lock, the interner reads the types
and spellings on the pinned write connection. It links the current spelling to
the id it finds, or inserts a new id if it finds none. Contradictory spellings of one id, or an unresolved id
with the requested type's current name, stop the operation. Upgrade every writer before overlapping deployments
using different spellings: an older interner can still mint from an outdated view of the database.

## Renaming and reconciliation

A stable spelling can be linked to the mapped spelling of the same CLR type. A GUID explicitly retired
with `ReadRetiredTypeAs<T>` identifies a separate historical type, including when it appears inside a
generic argument or array. Its database id stays readable as the surviving type. New writes use the id of
the surviving type's own canonical spelling, assigning one on first write if only retired ids exist. When
both spellings already point to one id, that id serves both purposes.

The interner can link a stable spelling to a mapped spelling while both still resolve.

> A type may be renamed safely only while it is **mapped** (the GUID is the rename-proof anchor). To switch a
> type to mapped and then rename it, deploy the two steps separately: deploy the mapping with the type under
> its existing name and let the application run once, then deploy the rename. The two cannot be combined in a
> single deployment.

The first deployment runs with both the old name form and the new GUID form resolving to the same `Type`, so
the reconciliation pass links them under one id. From then on the GUID carries the identity, and the rename in
the second deployment leaves every prior row resolving correctly through the shared id. (A type that stays
stable has no rename-proof anchor and cannot be renamed safely — another reason to map before renaming.)

## Reconciliation (first use)

On first use the interner reconciles every already-persisted type it can currently resolve, writing any
corrections under its write lock (see *Independence from the business transaction*), so the database records
this deployment's current view:

1. **Link the current spelling.** Compute the type's current canonical spelling under this deployment's
   mappings; if `TypeStrings` does not already hold it, insert it pointing at the same `TypeId` (stamped with
   `FirstSeenUtc`). This is what links a reclassified type's new spelling — e.g. a type persisted as a stable
   name that is now mapped — to its existing id.
2. **Record a rename.** Compute the type's current normalized fully-qualified name; if it differs from the
   recorded current name, append a `TypeNames` entry (next `Seq`, `FirstSeenUtc`) and update
   `TypeIds.CurrentName`.

The pass is idempotent and cheap, and a no-op once a deployment's spellings and names are recorded. A type
seen for the very first time is minted on demand the first time it is interned — its `TypeIds` row, first
spelling, and first name entry written together under the same lock.

## Deleted and unresolvable types

A stored spelling that no longer resolves to a .NET type — a removed type, or one renamed in a deployment that
skipped the map-first step — is simply skipped when the model loads. It contributes no `int -> Type` entry;
its rows sit inert.

A missing mapping gives `false` from `ITypeMap.TryGetId`. A malformed spelling, a type-map failure or a
broken dependency of a type that still exists stops the load before the interner can mint an id. A retry
after repair resolves the stored spelling to the original id.

For a genuinely missing mapping, a failure surfaces only if something calls `GetTypeId(id)` for such an id, and the only
callers are read paths resolving a stored row (`Tevent.TeventType`, `Store.ValueTypeId`, inbox/outbox
`TypeId`). So a throw means surviving data still references the type — it is not truly dead — and failing
loud, naming the id and its last-known name (*"interned type id 7, last known as
`MyApp.Sales.PurchaseOrder`, no longer resolves…"*), is the correct response.

This is why deleted types need no special handling: a genuinely dead type has no surviving rows pointing at
its id, so it is never looked up; a type that is looked up has surviving rows, so it is not dead. There is no
eager scan and no decommission flag to maintain.

## Independence from the business transaction

Interning a type-id is reference-data bookkeeping, **not** part of a domain change's consistency boundary: a
minted id that ends up unused (because the business transaction that triggered the mint later rolled back) is
harmless. So a mint is deliberately committed *independently* of any business transaction, on every engine.
The MVCC engines do this by suppressing the ambient transaction and running the mint in its own, serialised by
a cross-process advisory lock (`sp_getapplock` on SQL Server, `pg_advisory_lock` on PostgreSQL, `GET_LOCK` on
MySQL). The lock belongs to the database session that takes it, so each write takes it on a session of its own,
which no connection pool keeps open: ending that session is the release, whether the write succeeded, failed, or
lost its session to the server. A release command would have to run on the session, which a lost session can't
do, and its failure would hide the write's
([`SessionScopedLock`](../../Compze.Sql.Common/_internal/SessionScopedLock.cs)).

SQLite gets the same independence a different way, because it allows only one writer per database and does not
tolerate a second connection writing a database while a transaction holds its write lock. **On SQLite the
interner is given its own database**, separate from the business data
([`ISqliteTypeIdInternerConnectionPool`](../../Compze.TypeIdentifiers.Interning.Sqlite/_private/ISqliteTypeIdInternerConnectionPool.cs)),
an auxiliary database of the SQLite domain database, which says where it is
([the domain database owns its auxiliary databases](../../Compze.Sql.Sqlite/dev_docs/the-domain-database-owns-its-auxiliary-databases.md)).
A mint suspends any business transaction and runs in its own (`RequiresNew`) transaction on the interner
database: the connection's per-database write gate serialises minters in-process, and the single transaction
makes the find-then-insert atomic. Because the interner never opens a second connection to the business
database, the lock-ordering inversion that a shared database created (a business transaction holding the write
lock while reaching to mint) is structurally impossible. Two domains may share one interner database or keep
separate ones, by pointing at the same or different connection-string names.

## Indexing strategy

The writer checks the stored spellings on its locked connection before assigning an id. Indexes differ by engine:

- **MVCC engines** hold the cross-process advisory lock above across the whole mint. `TypeString` carries no index — it is unindexed
  payload of any length. The only indexes are the `TypeIds.Id` PK, the `TypeStrings.TypeId` FK index, and the
  `TypeNames(TypeId, Seq)` key.
- **SQLite** holds no cross-process advisory lock (it relies on its single-writer database), so it adds a
  **UNIQUE index on `TypeStrings.TypeString`** as the cross-process backstop: if two processes mint the same
  spelling at once, the loser's insert fails and its whole `RequiresNew` mint transaction rolls back, so a
  type's identity can never fork. SQLite imposes no key-length limit on a text index, so the unbounded string
  indexes cleanly.

(The considered alternative for the MVCC engines — a `binary(32)` hash column with a unique index as a
database-level dedupe backstop — was rejected: the advisory lock the reconciliation pass already needs makes
the extra index and its per-spelling round-trips redundant.)

## Referencing tables

The interned `int` is the type reference in `Tevent.TeventType`, `Store.ValueTypeId`
([Store schema](../../src/Compze.DocumentDb/Internal/SqlLayer/IDocumentDbSqlLayer.cs)), and the inbox/outbox
`TypeId` columns. All are `int` referencing `TypeIds.Id`.

The interner pieces — [`ITypeIdInternerPersistence`](../../src/Compze.TypeIdentifiers.Interning/ITypeIdInternerPersistence.cs)
and [`TypeIdInterner`](../../src/Compze.TypeIdentifiers.Interning/TypeIdInterner.cs) — live in the standalone
`Compze.TypeIdentifiers.Interning` package and carry the three-table operations, the in-memory maps, and the
reconciliation pass. The engine-specific `ITypeIdInternerPersistence` implementations stay in each SQL engine
project. A single `TypeIdInterner` serves every engine, and its caching is uniform: because a mint commits
independently of the business transaction on every engine (durable the moment it is written), both the
`id -> Type` and `Type -> id` directions are always safe to cache.
