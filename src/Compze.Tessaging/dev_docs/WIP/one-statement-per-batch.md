# One database command per delivery batch at each end


**The stream still waited for database calls per tessage.** Replacing them with one command at each end
raised durable SQL Server throughput from 657 to 2,273 tevents handled per second with ten publishers
and `HandlingOrder.Unordered`. With ordered handling the gain was 10%. No measured throughput loss held
outside the run-to-run spread. A lone tevent on MySQL took about half a millisecond longer.

[Measurements](#end-to-end-results) · [Guarantee](#why-this-preserves-exactly-once-delivery-in-order) ·
[Deadlocks](#deadlocks-between-marking-and-numbering)

## What still limits a stream on main

With ten units of work publishing at once and the receiver handling with `HandlingOrder.Unordered`, **the stream still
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
[rounds and the fix to SQL Server's numbering plan](assigning-sequence-numbers-to-a-pairs-committed-rows.md).

**Leave marking to the stream.** On SQL Server, 0.011 ms per row separates the whole mark from its loop.
Even on MySQL, with its expensive commits, the difference was about 0.08 ms. Sharing the numbering commit
would still require the update, would need a round even when nothing else is published, and would make a
stream wait for the other streams' numbering or leave the mark outstanding at handover. A single update
has its own atomic commit and lets the stream wait for exactly what it delivered.

## Why this preserves exactly-once delivery in order

A batch belongs to one pair. The [delivery stream](delivering-a-pairs-queued-tessages-in-batches.md) takes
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
- **M < H and M ≠ P.** Reject the head and everything after it. No later predecessor equals M.
  The rejection carries M. When M lies above P the sender can still reconcile a stranded row at M and retry.
  The known ambiguity about earlier stranded rows is unchanged.

One stored advance is equivalent to those individual advances because no intermediate mark can be seen
outside the transaction. The first contact must be decided against zero even when two requests race.
The sender's turn covers registration through queueing after commit. It prevents two connections of the same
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
  partial replay. A gap is rejected until the head declares the actual mark. Only the expected tommands run.
- A connected client delivers 100 tommands and disconnects after acknowledgement. The receiver stops
  during the second handler. It recovers the 99 unhandled tommands in order with no sender to redeliver.
- Reading the second observed tevent fails after the first was readable. Both return after restart, once
  each, in order, for both handlers and observers.
- The existing delivery specifications stop the exchange before receipt, after receipt, before and
  after the sender's mark. They also cover a lost acknowledgement, a changed advertisement and the batch caps.

## Deadlocks between marking and numbering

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

- A round starts over, including taking the lock, reading the bound and assigning numbers. It passed
  nothing to a stream from the aborted transaction.
- A mark repeats only the same update. The stream has already received the receiver's acknowledgement.
  No tessage is posted again to retry that update.
- Other failures, including an uncertain commit, still escape. The next start finds whatever committed.
- The public specifications induce a real deadlock between two other transactions on the sender's database.
  They inject the resulting driver exception at the next numbering or marking command, wait for the repeat
  before sending a third tommand and check the receiver handles all three once in order.

## Comparing the builds

Threadripper ran both endpoints and its own database servers. Debug builds, Microsoft DI, named pipes.
The [rounds study](assigning-sequence-numbers-to-a-pairs-committed-rows.md) supplied the ten facts, and the
[batching study](delivering-a-pairs-queued-tessages-in-batches.md) the backlog.

- Main with probes is `a3ea2c6b6` on `one-statement-per-batch-measurements`. The same probes on the change
  at `caa2237a4` are `5e96d517a` on `one-statement-per-batch-measured`. Neither set of probes ships.
- Each engine, fact and durability ran separately in a fresh test process, with a warmup of 1,000 tevents
  at ten units of work at once, followed by a tenth of the throughput round. One round is 2,000 tevents,
  or 600 on durable MySQL, divided evenly across the pairs. Each publishing unit of work sends one tevent.
  A backlog is a separate case with 10 to warm up and 500 in one unit of work, timed from commit until
  the last handler, with `HandlingOrder.Unordered`. Latency is the median of 50 lone tevents after warming up
  with 20, each published once its predecessor was handled.
- Reproduce one case on either measurement branch with
  `C-Test -NoBuild -Filter 'FullyQualifiedName~CounterLockStudyMeasurements.TenAtOnce__None__Full' -Combinations 'MsSql:Microsoft:NamedPipes' -ShowOutput`
  after `C-Build`. Replace the fact with `Backlog`, `TenAtOnce`, `OneAfterAnother`, `FourPairs` or `Alone`
  and append `__Full` or `__Fastest`. The other engines are `PgSql` and `MySql`.

## End-to-end results

On 2026-12-16, 07:36–08:12 on threadripper, two alternating passes of the 36 cases, main first.
For the three throughput means that were lower, two more passes in reverse order, for 156 isolated
processes in all. All passed. None reported a deadlock retry. The earlier baseline and the build with
the deadlock are excluded. Each cell gives **main → changed**, the range of observations on each,
and the change in their arithmetic means. Throughput is tevents handled per second. Alone is latency
in ms, smaller is better. One at a time and four pairs use `Ordered`.

| Commits | Workload | SQL Server | PostgreSQL | MySQL |
|---|---|---:|---:|---:|
| Full | Ten, `Unordered` | 657 → 2266–2280 (+246.0%) | 853–886 → 2271–2332 (+164.7%) | 499–524 → 854–884 (+69.9%) |
| Full | Backlog of 500 | 662–675 → 2238–2523 (+256.1%) | 941–961 → 2741–2842 (+193.5%) | 529–530 → 1029–1080 (+99.2%) |
| Full | Ten, `Ordered` | 468–482 → 519–526 (+10.0%) | 641–645 → 658–690 (+4.8%) | 203–204 → 203–206 (+0.5%) |
| Full | One at a time | 431–435 → 409–485 (+4.2%) | 451–529 → 557–573 (+15.3%) | 149–153 → 149–152 (-0.7%) |
| Full | Four pairs | 1025–1038 → 1049–1058 (+2.1%) | 1093–1131 → 1145–1229 (+6.7%) | 405–417 → 410–434 (+2.7%) |
| Full | Alone, ms | 11.13–11.38 → 10.76–10.84 | 9.73–12.10 → 9.23–9.80 | 21.27–21.43 → 21.67–21.74 |
| Fastest | Ten, `Unordered` | 631–664 → 2358–2448 (+271.1%) | 872–890 → 2455–2631 (+188.6%) | 587–610 → 1556–1577 (+161.7%) |
| Fastest | Backlog of 500 | 620–680 → 2122–2435 (+250.5%) | 915–961 → 3207–3597 (+262.7%) | 580–600 → 1394–1569 (+151.1%) |
| Fastest | Ten, `Ordered` | 523–524 → 565–592 (+10.5%) | 722–732 → 750–763 (+4.1%) | 409–420 → 455–460 (+10.4%) |
| Fastest | One at a time | 448–467 → 511–535 (+14.3%) | 616–633 → 514–641 (-2.9%) | 390–404 → 402–412 (+2.5%) |
| Fastest | Four pairs | 1112–1139 → 1096–1167 (+0.5%) | 1170–1186 → 1241–1280 (+7.0%) | 858–900 → 893–905 (+2.3%) |
| Fastest | Alone, ms | 10.42–11.18 → 10.74–11.42 | 8.42–9.14 → 8.65–8.86 | 12.80–12.98 → 13.48–13.50 |

**Gate.** Count end-to-end throughput. A loss must persist beyond the run-to-run spread.
SQL Server gained 3.46× with ten publishers and `Unordered` on durable commits, 3.56× on a backlog and 10%
with ten publishers and `Ordered`. Four pairs sharing a database server were level or faster on
every engine. The three follow-ups, in run order, include all readings.

- SQL Server, one publisher, Full, 434/435/431/431 → 409/434/475/485. The initial loss reversed.
- PostgreSQL, one publisher, Fastest, 631/633/616/618 → 514/641/630/640. The first low run pulled
  the mean down 2.9%. Neither reverse-order pair showed a loss. The cause of the 514 is unknown.
- MySQL, one publisher, Full, 149/152/151/153 → 151/149/152/149. The means differ by one tevent/s.
  On MySQL a lone tevent's median latency rose by about 0.4 ms with Full and 0.6 ms with Fastest.

## What the stream spent per row

Ten publishers with `HandlingOrder.Unordered`, **admission + marking**, elapsed ms per row including commits.
Each figure divides the time across the two runs by the rows timed for that operation. The predecessor
read, transport, queueing and handling are outside both figures.

| Commits | Workload | SQL Server | PostgreSQL | MySQL |
|---|---|---:|---:|---:|
| Full | Ten, `Unordered` | 0.910 + 0.490 → 0.156 + 0.049 | 0.674 + 0.396 → 0.148 + 0.100 | 1.090 + 0.740 → 0.396 + 0.491 |
| Fastest | Ten, `Unordered` | 0.941 + 0.503 → 0.153 + 0.044 | 0.677 + 0.391 → 0.130 + 0.079 | 0.945 + 0.621 → 0.140 + 0.166 |

On durable SQL Server these two waits went from 1.400 to 0.205 ms per row. End-to-end time per row
went from 1.522 to 0.440 ms. The waits overlap publishing and handling, so the savings do not add directly.

## What the sender published meanwhile

Tevents published per second over the same runs. Each endpoint has a database of its own on the
same server. With faster delivery the two endpoints compete for that server while publishing
is still going on. The publisher can finish later even though the last handler finishes much sooner.
For example, on durable SQL Server with ten publishers and `Unordered`, the sender used to publish about
3,628/s while only 657/s reached the handler. Now it publishes about 2,555/s and 2,273/s reach the
handler. The earlier difference accumulated as backlog.

| Commits | Workload | SQL Server | PostgreSQL | MySQL |
|---|---|---:|---:|---:|
| Full | Ten, `Unordered` | 3557–3699 → 2523–2586 (-29.6%) | 3214–3393 → 2306–2416 (-28.5%) | 892–1027 → 916–951 (-2.7%) |
| Full | Ten, `Ordered` | 3382–3386 → 3196–3442 (-1.9%) | 3637–3782 → 3458–3513 (-6.0%) | 1122–1175 → 1174–1223 (+4.4%) |
| Full | One at a time | 460–532 → 465–546 (-1.2%) | 524–532 → 559–575 (+7.4%) | 155–158 → 152–158 (-0.3%) |
| Full | Four pairs | 1131–1198 → 1167–1207 (+1.9%) | 1132–1190 → 1212–1244 (+5.8%) | 435–439 → 430–468 (+2.7%) |
| Fastest | Ten, `Unordered` | 3918–4061 → 2759–2980 (-28.1%) | 3899–3932 → 2591–2757 (-31.7%) | 2420–2508 → 1724–1906 (-26.3%) |
| Fastest | Ten, `Ordered` | 4043–4068 → 3595–3744 (-9.5%) | 4176–4253 → 3962–4103 (-4.3%) | 2172–2602 → 2559–2581 (+7.7%) |
| Fastest | One at a time | 532–539 → 610–624 (+15.2%) | 620–637 → 596–644 (+0.0%) | 428–435 → 432–441 (+1.2%) |
| Fastest | Four pairs | 1288–1327 → 1301–1309 (-0.2%) | 1225–1282 → 1314–1346 (+6.1%) | 930–959 → 938–953 (+0.1%) |

The endpoints and database servers shared one machine. These figures do not isolate the cost of
publishing without delivery or predict the rate on separate servers.
