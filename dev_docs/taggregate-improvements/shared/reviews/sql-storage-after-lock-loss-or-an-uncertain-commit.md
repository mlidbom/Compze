# Can SQL storage lose a committed change?

At `3bc36437e`, all three SQL layers rely on the same two assumptions. Only the current memory image writes the
tables, and its committed taggregates match the rows. The code review found a gap in each assumption. The two
specifications below describe what would settle each case through the public API. Neither fault was observed in a
database run.

On 2026-12-07 the existing public-API controls passed on threadripper with Microsoft DI and NamedPipes on each engine.

| What the specifications exercised | SQL Server | MySQL | PostgreSQL |
| --- | ---: | ---: | ---: |
| Orderly handover rejects the disposed holder's pending change and preserves the successor's change on reload | 3 passed | 3 passed | 3 passed |
| Failure during prepare preserves the original state in memory and in a new memory image | 2 passed | 2 passed | 2 passed |

The filter also selected nine JSON-files handover cases. All 24 cases passed.
[SQL handover specifications](../../../../test/Compze.Tests.Integration/CQRS/MemoryImageStateStore/Given_a_memory_image_of_a_store_kept_in_the_domain_database_holding_its_tables.cs)
and [SQL prepare-failure specifications](../../../../test/Compze.Tests.Integration/CQRS/MemoryImageStateStore/Given_a_memory_image_state_store_kept_in_the_domain_database.cs).

## A former holder of the tables' lock

**Specification.** Once a second memory image has loaded the tables and committed a change, the former holder must
be unable to commit to those tables. A fresh memory image must read the second holder's acknowledged change.
The former holder's unit of work and the durable state are separate observations. For example, two changes to
different properties of a taggregate let the reader distinguish a lost change from an intentional replacement.

`DatabaseProcessLockSession` waits 30 seconds between keepalive commands. Detection can take longer if a command
waits for its timeout. `TaggregateTableStorage.Prepare` and `WriteAll` check a local field set by the keepalive's
failure callback. None of the three SQL layers checks ownership in the transaction that changes the rows.
`StorageLock.Dispose` drains writes during orderly disposal. The database releasing a dead session's lock does
not invoke that disposal path.

**Proposed protection.** Give each holder a new generation in the database before it loads the tables. Each writing
transaction checks its generation under a shared lock held through commit. Installing the next generation takes an
exclusive lock on the same row. This orders in-flight writes with the successor's load and rejects the former holder
after handover, including deletes and `WriteAllToStorage`. The cost is one locking read per writing transaction
and one update per handover. Batching may avoid an extra round trip. Handover can wait for in-flight transactions.
This protects acknowledged changes across handover. A promise that writes stop at the instant of session death,
even before a successor takes over, is stronger.

## A unit of work whose commit outcome is unknown

**Specification.** If the database durably accepted a change and the unit of work reports an uncertain outcome, the
memory image must recover the committed state or refuse to serve stale state. A later successful change to a
different property must preserve the first change in a fresh memory image. The test needs independent evidence
that the first change was durable before recovery or any subsequent write.

The [storage design](../the-memory-image-state-store-in-tables.md#memory-follows-only-a-committed-transaction)
already acknowledges stale memory after an uncertain commit. PostgreSQL and MySQL use
`DatabaseTransactionAsTheDecision`, which can report `InDoubt`. SQL Server delegates the decision to SqlClient.
`TaggregateUnitOfWork` inherits an empty `OnInDoubt`. Completion releases the unit of work's locks, and only the
commit notification installs the new state. All three SQL layers replace the snapshot without checking its previous
version. A reload can repair stale memory while the database still holds the committed state.

The existing prepare-failure specification establishes a **known rollback**. Throwing as the caller's scope is
disposed after a successful transaction establishes a different outcome again, because the memory image has already
received the commit notification. Neither establishes the required pair of observations. I found no common public
test hook that supplies independent proof of durability and an uncertain result to the memory image.

**Proposed protection.** If a prepared SQL write's outcome cannot be established, stop serving that memory image
before its taggregate locks are released. A fresh memory image reloads whatever the database committed. Ending the
process follows the JSON-files storage's precedent and stops the entire host. Invalidating only the affected memory
image would require every read and write entry point to honor that state. Either adds no SQL round trip to a
successful commit. Verify how each provider classifies an ambiguous result before relying on its notification.
Checking a version on each changed or deleted row can also detect stale writes, but stale reads still need a
recovery policy. These costs describe operations, not measured timings.
