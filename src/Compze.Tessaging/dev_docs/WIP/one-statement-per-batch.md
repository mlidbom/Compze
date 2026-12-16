# One database command per delivery batch at each end

## What still limits a stream on main

With ten units of work publishing at once and the receiver handling with `HandlingOrder.None`, **the stream still
waits for per-tessage writes for most of its time**. The first isolated run on threadripper, 2026-12-16, with
`CommitDurability.Full`, measured the following on main at `54d652c17` with the probes of `a3ea2c6b6`.

| Engine | Published/s | Handled/s | Inbox writes, ms/row | Outbox writes, ms/row | Mark including commit, ms/row |
|---|---:|---:|---:|---:|---:|
| SQL Server | 3,353 | 605 | 1.012 | 0.511 | 0.522 |
| PostgreSQL | 3,193 | 875 | 0.664 | 0.391 | 0.398 |
| MySQL | 1,006 | 509 | 1.024 | 0.661 | 0.743 |

The SQL Server run handled 2,000 tevents in 3,306 ms. Admission's loop took 2,024 ms and the marking loop took
1,029 ms for 2,013 rows. Each measurement divides by the rows that finished that step during the timed run.
The last mark of warmup can finish during it and the last mark of the run can finish after the last handler.
These are elapsed times in the two loops, including the database work and waits. Only the comparison with the
changed build can say how much of that time we can save. The old estimate of 2 to 3 ms per row predates the
[rounds and the fix to SQL Server's numbering plan](taking-a-pairs-sequence-from-its-committed-rows.md).

**Keep the mark in the stream.** On SQL Server, 0.011 ms per row separates the whole mark from its loop.
Even on MySQL, with its expensive commits, the difference was about 0.08 ms. Sharing the numbering commit
would still require the update, would need a round even when nothing else is published, and would make a
stream wait for the other streams' numbering or leave the mark outstanding at handover. A single update
has its own atomic commit and lets the stream wait for exactly what it delivered.

## Why this keeps exactly-once delivery in order

A batch belongs to one pair. The [delivery stream](delivering-a-pairs-waiting-tessages-in-batches.md) takes
consecutive positions from its head, recomputes the head's predecessor from the durable dispatching rows on
each attempt, and has each following tessage declare the preceding position. The receiver checks the chain
before using its bounds. A missing or stranded row can end a batch. Only the head can cross a hole.

Let the batch run from H through L, declaring P before H. Let M be the locked admission high-water mark
for this sender, zero on first contact. One set insert and one advance to L in the same transaction
implement these cases.

- **M = P.** H can be admitted. Every next position declares exactly the mark its predecessor leaves.
  Insert H through L, even when H is greater than P + 1.
- **H ≤ M < L.** The prefix through M is a replay. M + 1 declares M, then the same induction applies.
  Insert only M + 1 through L.
- **M ≥ L.** The whole batch is a replay. Acknowledge it without advancing, registering, observing or
  handling any of it again.
- **M < H and M ≠ P.** Refuse the head and everything after it. No later predecessor equals M.
  The refusal carries M. When M lies above P the sender can still reconcile a stranded row at M and retry.
  The known ambiguity about earlier stranded rows is unchanged.

One stored advance is equivalent to those individual advances because no intermediate mark can be seen
outside the transaction. The first contact must be decided against zero even when two requests race.
The sender's turn covers registration through queueing after commit. It keeps two connections of the same
sender from overtaking one another. The database guard and unique keys protect durable admission.

- **Receiver interrupted during admission.** The mark, the new rows and the reading of new bodies for observers
  are in one transaction. Failure of any one rolls back the lot. A failure whose commit is uncertain stops
  registration. The next start recovers what committed and a replay supplies what did not.
- **Receiver interrupted after admission or during handling.** Insert in stream order so generated ids put
  the new rows in that order on recovery. The recovery scan takes the remaining unhandled rows before new
  deliveries. The handling transaction still decides each handler's work and its success together. A lost
  acknowledgement cannot create a second place for an already admitted tessage.
- **Reply lost, sender stops, or the mark fails.** The sender marks only the acknowledged ids for the bound
  receiver, all in one update. It retires them only after the update succeeds. If the update did not commit,
  recovery sends them again. If it did, recovery skips them. Either outcome of an uncertain commit is safe.
  Another connection can mark overlapping ids again without disturbing either stream's other rows.
- **Replacement.** A new process of the receiver recovers the same inbox. A successor with a different endpoint
  id cannot take over a bound tommand. Neither endpoint discovers a new route as part of marking or admission.
  Numbering, handling order, retries, permanent failures and the stream to the endpoint itself stay as they are.

## How each database applies the rule

The three adapters get the same `InboxBatch`. It validates the sender, the head and every link. Given the
mark the command locked and the number of inserted rows, `VerifyAdmission` applies the predecessor rule to
each position and checks that count inside the transaction. Only the new suffix is read for observers and
queued for handling. Type ids are interned before taking the command's connection, as for a single tessage.

| Engine | One admission command | One marking update |
|---|---|---|
| SQL Server | Lock the mark or its key range on first contact. Insert the new rows from `OPENJSON` in sequence order. | Join `OPENJSON` of the acknowledged ids and seek the dispatching rows. The command text stays the same at every batch size. |
| PostgreSQL | One statement. Lock the previous mark, advance with a conditional upsert, and join its `RETURNING` row to the three arrays of ids, types and bodies. Insert in array order. | Match the ids with `ANY` of a UUID array. |
| MySQL | Lock the mark, opening it at zero on first contact. Insert the new rows from a parameterized derived table in sequence order and advance under the same lock. Check the counts of both writes. | Drive primary key lookups from the acknowledged ids. |

SQL Server and MySQL send several statements in one admission command. The wire, schema and public API
stay the same. A repeated mark logs the count already marked and the batch ids. The command need not
identify which rows a competing connection marked first.

The order that matters on restart is the order of the generated ids. Each insert explicitly orders the
rows by position. SQL Server [assigns identity values in the select's order](https://learn.microsoft.com/en-us/sql/t-sql/statements/insert-transact-sql?view=sql-server-ver17).
PostgreSQL [applies the sequence to the ordered result](https://www.postgresql.org/message-id/29386.1528813619%40sss.pgh.pa.us).
InnoDB [assigns increasing values as the insert proceeds](https://dev.mysql.com/doc/refman/8.4/en/innodb-auto-increment-handling.html).
Other senders can have ids between these without changing this pair's order.

## What the specifications exercise

- The public receiver gets a batch ahead of its predecessor, then the missing run, a full replay and a
  partial replay. A gap is refused until the head declares the actual mark. Only the expected tommands run.
- A connected client delivers 100 tommands and disconnects after acknowledgement. The receiver stops
  during the second handler. It recovers the 99 unhandled tommands in order with no sender to redeliver.
- Reading the second observed tevent fails after the first was readable. Both return after restart, once
  each, in order, for both handlers and observers.
- The existing delivery specifications stop the exchange before receipt, after receipt, before and
  after the sender's mark. They also cover a lost answer, a changed advertisement and the batch caps.

## When marking met a numbering round

The first build, `3d5db4d5f` with probes at `779c544de`, used `TessageId IN (...)` on MySQL.
Two measurements failed. InnoDB's deadlock reports at 07:23:18 and 07:30:26 on threadripper both showed
the update of `IsReceived` against the update of `DeliveryStreamSequenceNumber`. The two statements
intended to change disjoint rows. In the first report the mark held primary records 2 through 139 on
one page and waited for 144. The round held 144 and 145 and waited for 137. InnoDB rolled the round back.
In the second report the round was the victim again. The failed measurements do not enter the comparison.

**Why a disjoint write set alone was insufficient.** A scan could lock records on the way to testing the
predicate. Even unnumbered rows could be in the mark's path. The correction at `caa2237a4` makes every mark
require a non-null sequence number, as well as an acknowledged id and the bound receiver. Each round still
updates only the unnumbered rows selected under the numbering lock, by id and receiver. Its other writes
are to the counter table. The stream receives those ids only after the round commits.

- **MySQL.** The mark drives the update from the acknowledged ids using
  [`STRAIGHT_JOIN`](https://dev.mysql.com/doc/refman/8.4/en/join.html) and
  [`FORCE INDEX (PRIMARY)`](https://dev.mysql.com/doc/refman/8.4/en/index-hints.html). Each lookup supplies
  both key columns. The round also supplies the whole primary key per row. On the test database that
  deadlocked, `EXPLAIN` for 2, 10 and 100 ids showed a range on the receiver's stream-position index for
  the first version. For the correction it showed `eq_ref` on `PRIMARY` for each of those sizes and a
  constant lookup at one. Thus the mark can go straight to the already numbered rows. The round's reads
  of the unnumbered rows are consistent reads.
- **PostgreSQL.** The round joins its array of ids and numbers. The mark matches the id array with
  `ANY`. Each update [locks the rows it updates](https://www.postgresql.org/docs/current/explicit-locking.html).
  Their table-level `ROW EXCLUSIVE` locks are compatible. A scan does not lock nonmatching rows for update.
- **SQL Server.** A loop join from the acknowledged ids seeks the dispatching table's clustered primary key.
  The numbering update also seeks. Its reads use the filtered index of unnumbered rows and the tessage
  table. A mark targets at most 100 keys and a round at most 500 across all its receivers, well below
  the [usual escalation threshold of 5,000 locks on a table reference](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide?view=sql-server-ver17).
  An exclusive table lock cannot be granted while the other writer holds an incompatible intent lock.
  A writer that already has the table lock can block the other. The caps alone do not rule out escalation
  under memory pressure, or deadlocks involving other locks.

**The fallback does not depend on a plan.** Previously either victim escaped its background loop and
`TaskRunnerCore` reported a fatal failure, stopping the endpoint. Now only the engine's deadlock victim
error (SQL Server 1205, PostgreSQL 40P01, MySQL 1213) permits another attempt. The failed operation
must have owned its transaction and the round must still be running. A warning identifies the engine,
operation and attempt. There are five attempts in all, so a persistent failure still stops the endpoint.

- A round starts over, including taking the lock, reading the bound and assigning numbers. It handed
  nothing to a stream from the aborted transaction.
- A mark repeats only the same update. The stream has already heard the receiver's acknowledgement.
  No tessage is posted again to retry that update.
- Other failures, including an uncertain commit, still escape. The next start finds whatever committed.
- The public specifications induce a real deadlock between two other transactions on the sender's database.
  They inject the resulting driver exception at the next numbering or marking command, wait for the repeat
  before sending a third tommand and check the receiver handles all three once in order.

## Comparing the builds

Threadripper ran both endpoints and its own database servers. Debug builds, Microsoft DI, named pipes.
The [rounds study](taking-a-pairs-sequence-from-its-committed-rows.md) supplied the ten facts, and the
[batching study](delivering-a-pairs-waiting-tessages-in-batches.md) the backlog.

- Main with probes is `a3ea2c6b6` on `one-statement-per-batch-measurements`. The same probes on the change
  at `caa2237a4` are `5e96d517a` on `one-statement-per-batch-measured`. Neither set of probes ships.
- Each engine, fact and durability ran separately in a fresh test process, with a warmup of 1,000 tevents
  at ten units of work at once, followed by a tenth of the throughput round. One round is 2,000 tevents,
  or 600 on durable MySQL, divided evenly across the pairs. Each publishing unit of work sends one tevent.
  A backlog is a separate case with 10 to warm up and 500 in one unit of work, timed from commit until
  the last handler, with `HandlingOrder.None`. Latency is the median of 50 lone tevents after warming up
  with 20, each published once its predecessor was handled.
- Reproduce one case on either measurement branch with
  `C-Test -NoBuild -Filter 'FullyQualifiedName~CounterLockStudyMeasurements.TenAtOnce__None__Full' -Combinations 'MsSql:Microsoft:NamedPipes' -ShowOutput`
  after `C-Build`. Replace the fact with `Backlog`, `TenAtOnce`, `OneAfterAnother`, `FourPairs` or `Alone`
  and append `__Full` or `__Fastest`. The other engines are `PgSql` and `MySql`.
