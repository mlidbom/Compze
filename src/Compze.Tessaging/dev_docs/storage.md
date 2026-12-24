# What Tessaging stores in the domain database

This document takes a developer who is new to the Tessaging code from zero to understanding its storage —
whose database it is, which tables Tessaging creates in it, how an endpoint's storage is segregated from its
neighbors', how one-process-per-endpoint is enforced, and how schemas come to exist. It is a companion to
[Tessaging](tessaging.md), which explains why storage is shaped this way (the consistency
law and the domain/endpoint/process triad).

## The database belongs to the domain; endpoints join it

An exactly-once endpoint declares the **domain database it joins** (`MsSqlDomainDatabase(...)`,
`MySqlDomainDatabase(...)`, `PgSqlDomainDatabase(...)`), never a database of its own. The database is the domain's: the domain's aggregates, query models, and stores live in it, and
the exactly-once machinery's atomicity *is* its co-location with that data — the outbox row commits inside
the sending execution's transaction, the inbox's handled-bookkeeping inside the receiving execution's.

The declaration goes through `ExactlyOnceEndpointBuilder.ConfigurePersistence`: the named domain database
registers the engine's connection pool, and the engine's Tessaging sql layer (`MsSqlTessagingSqlLayer()` and
kin) registers the type-id interner, the database's process locks, and Tessaging's SQL layers for that
engine — inbox, outbox, durable peer registry, and the endpoint catalog, each contributing its own
schema-creation SQL as it registers.

Any number of endpoints join one domain database. A best-effort endpoint has no database and none of the
below.

## Each endpoint owns a prefixed table-set

`EndpointTableSet` (`Compze.Tessaging._internal.SqlLayer`) names the ten tables an endpoint owns, each
prefixed with the endpoint's name:

| Table | Holds |
|---|---|
| `«Name»_InboxTessages` | Admitted tessages still owed handling, and those marked failed: identity, delivery stream position, body, handling status, and how the handling failed. A tommand that acts outside the database also has its current attempt there: its number, its phase, the runner generation that began it and when a delayed retry is due. The unit of work that handles a tessage deletes its row |
| `«Name»_TommandRunnerOwnership` | The right to run the endpoint's tommands that act outside the database, in one row: the store's id, and the generation of the runner that holds it, which fences its database transitions |
| `«Name»_InboxDeliveryStreamAdmissions` | Per-sender admission high-water marks: the inbox admits a tessage exactly when the pair's mark equals its declared predecessor |
| `«Name»_OutboxTessages` | Sent tessages that a receiver's dispatching row still refers to. A tessage bound to no receiver, such as a tevent no peer subscribes to, has no row |
| `«Name»_OutboxTessageDispatching` | Per-receiver delivery bookkeeping: each row's `DeliveryStreamSequenceNumber`, null until the outbox's numbering assigns it, receipt, and `IsStranded`. Outbox cleanup, in passes a second apart, deletes each receiver's received rows that no declared predecessor can need any more: of each receiver, the last received row before the first one still to be delivered stays. A stranded row stays too, and doesn't hold back the deletion of those delivered after it |
| `«Name»_OutboxDeliveryStreamCounters` | Per-receiver delivery stream counters: a round of the outbox's numbering advances one as it gives the pair's committed dispatching rows their sequence numbers. One row, under an id no receiver has, is the lock that runs the rounds one at a time |
| `«Name»_OutboxHeldTevents` | One row for each tevent and required peer that the tevent is held for, beside the tevent's ordinary rows, until the peer's advertisement decides whether the peer gets it: [holding exactly-once tevents for required peers](holding-exactly-once-tevents-for-required-peers.md) |
| `«Name»_OutboxHeldTeventTypeClosures` | What could match the type of a held tevent when it was published: the ids of the types in its type closure, one row for each |
| `«Name»_Peers` | The stored identity of each known peer |
| `«Name»_PeerHandledTessageTypes` | Each known peer's advertisement, one row per type |

The prefix is what makes an exactly-once endpoint's name **identifier material**: a letter followed by
letters, digits, or underscores, at most **28 characters**. The cap is derived, not chosen: 63 (PostgreSQL's
identifier byte limit, the strictest of the three backends) minus 35 (the longest identifiers the schemas
generate beyond the name: `IX_«name»_OutboxTessages_Unique_TessageId`, and PostgreSQL's auto-named
`«name»_InboxDeliveryStreamAdmissions_pkey`) — the derivation is documented in
`EndpointTableSet`'s remarks, and whoever adds a longer generated identifier re-derives it. A
non-conforming name fails loud at composition (`EndpointTableSet.AssertValidTablePrefix`), never sanitized silently: a
silently altered name would silently re-home the endpoint's storage.

Creating an endpoint needs nothing beyond the `CREATE TABLE` rights the framework's startup
schema-creation already uses, on every backend identically — so creating an endpoint requires only a
handful of lines and no additional operational steps. Decommissioning an endpoint's storage means dropping its
prefixed table-set and deleting its catalog entry (rejected while its process lock is held); the
administration operation for that act does not exist yet — it is parked as a todo at the catalog surface,
awaiting its first consumer.

## The domain-level tables are deliberately unprefixed

The **type-id interner**, the **tevent store**, the **document db**, and the **endpoint catalog** carry no
endpoint prefix: they are the domain's data, shared by every endpoint that joins. The **memory image state store**'s
table has none either: a domain database has at most one memory image state store. Two endpoints sharing
tevent-store tables in one domain database is the design, not a collision — the database is the domain's.

One interner per domain database means co-located endpoints agree on interned type-ids by construction: the
interner table lives in the domain database.

## The endpoint catalog

One shared table per domain database — `EndpointCatalog` — is Tessaging's only shared table: domain-level
data *about* endpoints, inherently shared. Columns: `EndpointName` (primary key), `EndpointId` (unique),
and `CreatedUtc`.
Its SQL surface is `ITessagingSqlLayer.IEndpointCatalogSqlLayer`, implemented per backend. It enforces:

- **Name uniqueness**: a name only ever belongs to one endpoint. A second endpoint claiming an occupied
  name with a different `EndpointId` fails its start loud, immediately.
- **Identity stability**: an `EndpointId` never silently re-keys itself under a new name — renaming an
  endpoint means decommissioning the old storage. Also loud and immediate.
- **One process per endpoint**: the process lock, below.

The catalog also lists the endpoints that inhabit the database (`IEndpointCatalogSqlLayer.GetEntriesAsync`): a migration of
the database's serialized data finds each endpoint's inbox and outbox by it.

## The process lock

An endpoint runs in exactly one process at a time, enforced by a **process lock** — exclusivity a live
holder holds, never a time-bounded lease (`EndpointProcessLock`,
`Compze.Tessaging._private.EndpointCatalog`). It is one of the domain database's process locks
(`IDatabaseProcessLocks`, in `Compze.Internals.Sql.Common.ProcessLocks`), named for the endpoint, which each engine's
database package, such as Compze.Internals.Sql.MicrosoftSql, provides: the memory image state store takes another of them for its
tables. A heartbeat lease was the previous design and was abandoned
on principle: no timeout can distinguish a paused-but-alive holder from a dead one, so under enough load a
live holder's lease went stale and a claimant legitimately split the endpoint across two processes.

- **Claimed as the first act of starting to listen** — whether this process may run the endpoint at all is
  decided before anything else touches the database, and before any endpoint state mutates, so a rejected
  claim leaves the endpoint fully un-started.
- **The lock is a session-scoped database lock on a dedicated held connection** (MS SQL `sp_getapplock`
  session-owned, PostgreSQL `pg_try_advisory_lock`, MySQL `GET_LOCK`): it lives exactly as long as the
  session, so a crashed process's lock is released when the server notices its connection die — the
  endpoint's next process claims it with **no waiting and no manual cleanup** — and no pause, however
  long, can lose a live holder's lock: there is no timeout for load, a debugger, or a machine sleep to
  overrun.
- **A claimant finding the lock held is rejected immediately and loudly**
  (`EndpointAlreadyRunningInAnotherProcessException`, naming the holding process): the lock being held is
  itself proof of a live holder, so there is nothing to wait out.
- **Unless the endpoint hands over between processes** (`ExactlyOnceEndpointBuilder.EnableProcessHandover`): then the
  claimant requests handover by holding a separate **handover request lock**, a process lock alongside
  the endpoint's lock (`IDatabaseProcessLocks.TryTakeWithHandoverAsync`), and waits. The holder polls for a request every 500 ms
  with one statement that takes no lock (`FindHandoverRequesterAsync`: `pg_locks`, `IS_USED_LOCK`, `APPLOCK_TEST`), and on receiving
  a request, stops, disposes its container, and releases the lock last. The claimant releases its request lock with a statement
  before it holds the endpoint, so that it never finds its own request. The design and its walk through the guarantees:
  [an exactly-once endpoint hands over between processes](DONE/an-exactly-once-endpoint-hands-over-between-processes.md).
- **The held session is kept alive by a periodic ping** (`DatabaseProcessLockSession`), defeating infrastructure
  that reaps idle database sessions. The ping failing means the domain database is unreachable from the
  holding process — the one way a live holder can lose the lock — and is a fatal failure
  (`EndpointProcessLockSessionLostException`), which stops the endpoint at once, as `FatalFailures` describes.
- **Taking the lock records its holder** in the database's `DatabaseProcessLockHolder` table: what it holds the lock
  for, which process, on which machine, and since when. Advisory bookkeeping for the rejection message and
  administration; the lock itself is the enforcement, so a crashed process's lingering record blocks
  nothing.
- **Released at the stop**, last: after the stop has closed the engine to units of work that would begin publishing or
  sending, joined those that began before, and drained the observers — once nothing in the process publishes or sends
  to the domain database. A unit of work that would begin publishing or sending after the close is rejected, so it rolls
  back, and an outbox row is never written after the endpoint's next process has loaded its backlog.
- Every catalog act runs with the ambient transaction suppressed — the lock is its own act, never part of
  a business transaction. No clock synchronization is assumed: nothing about the lock is a timestamp.

## Schema creation

Each SQL layer contributes its schema-creation SQL as part of registering itself (the per-backend
`«Engine»SchemaContribution` registrars), and all contributions run as one suppressed-transaction batch
before the database's first use — before any business transaction takes a lock.

Several endpoints joining one fresh domain database create the shared schemas concurrently — from one
process (a host starts endpoints in parallel) or many — and IF-NOT-EXISTS guards are not concurrency-safe
DDL. Schema creation therefore serializes under the engine's advisory lock: MS SQL
`sp_getapplock`, PostgreSQL `pg_advisory_lock`, MySQL `GET_LOCK`. The locks are session-scoped, so the lock
and the batch share **one** connection, of the creation's own and unpooled, and ending its session is the
release, however the batch went (`SessionScopedLock` in Compze.Internals.Sql.Common). That is correct across
connections and across processes.

## Per-backend specifics worth knowing

- **MySQL datetime columns are `datetime(6)`**: plain `datetime` has second precision.
- **MS SQL uses `datetime2`; PostgreSQL uses `timestamptz`.** All backends read timestamps back as UTC.
- **The catalog's race-safe insert differs per engine**: MS SQL `WITH (UPDLOCK, HOLDLOCK)`, MySQL
  `INSERT IGNORE` (with a pre-insert id-consistency read covering its swallow-anything caveat), PostgreSQL
  `ON CONFLICT (EndpointName) DO NOTHING`.

## Where the behavior is pinned

`test/Compze.Tessaging.Specifications/Storage/EndpointTableSet_specification.cs` pins the prefix and name
rules; `test/Compze.Tessaging.IntegrationSpecifications/SharedDomainDatabases/Given_two_exactly_once_endpoints_joined_to_one_domain_database.cs`
proves two endpoints conversing exactly-once inside one domain database, the catalog listing both, and the
catalog's identity rules;
`Given_two_hosts_each_starting_an_endpoint_with_the_same_name_and_id.cs` and
`Given_a_domain_database_storing_a_crashed_process_catalog_entry.cs` pin the lock rejection and the
crash-recovery start — the lock, not the lingering bookkeeping, decides.
