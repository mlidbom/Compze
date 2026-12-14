# Taking a pair's sequence from its committed rows: design study

## Status

A design study, begun 2026-12-14 by the haigent taking-the-sequence-from-committed-rows, briefed by compze-owner-rep on
Magnus's yes on topic `e58f0b6da326407281e06f0da8623a86` ("Another tessaging performance study"). Nothing of it is built on
main, and nothing is built beyond a prototype without Magnus's go on the design.

- **Where it came from:** [delivering a pair's waiting tessages in batches](https://github.com/mlidbom/Compze/blob/in-order-per-key-design-study/src/Compze.Tessaging/dev_docs/WIP/delivering-a-pairs-waiting-tessages-in-batches.md)
  (topic `872c58eabf324e46ab959e76e564a287`) lifts the delivery stream's limit, and names the next one: a sender's units
  of work that publish to one receiver commit one at a time.
- **Done so far:** the design, and the guarantee walked through it. Magnus answered on topic
  `cd8b924d57224c3692e905235eb0d17a` that the order it keeps is the same guarantee in substance, with compze-owner-rep's
  two conditions, both met below: every receiver sees the tessages it shares with another in the same relative order,
  and the documents state the promise precisely. Build it only if the prototype's numbers are good.
- **The prototypes,** on branches that won't go to main: `taking-the-sequence-prototype`, numbering in rounds and then units of
  work that number themselves, and the baselines `taking-the-sequence-baseline-main` and `taking-the-sequence-baseline-batching`,
  each with the measurements' class. Measured on threadripper, below; SQL Server's numbers are to be measured again.
- **The recommendation:** one more iteration before deciding, below, put to Magnus on topic `4c26e7b0e1f74102949fe29bd9273adc`.

## The headline

A unit of work writes its outbox rows with no sequence number, and takes no lock for them. The outbox numbers the
committed rows itself, round by round, in the order they were written, and each delivery stream delivers its own rows in
that order. Nothing a unit of work holds waits for another's commit, so units of work that publish to one receiver commit
side by side, and the database can group their waits for the disk.

- **The guarantee:** exactly-once is unchanged, by today's constructions: a number, once delivered, names one tessage for
  good. The order is the same in substance, by construction: a unit of work's tessages come after those of every unit of
  work that committed before it wrote its own, so after everything it could have seen. Every receiver gets the tessages it
  shares with another in the same relative order. A row that commits late is never skipped: it has no number until the
  outbox gives it one, after everything numbered before.
- **What it gives up:** delivery in exactly the order the sender's database committed. Two units of work whose commits
  overlap, so that neither could see the other's work, may be delivered in either order. Today the counter's lock makes
  their commits not overlap.
- **What it costs:** the numbering's statements, five to nine round trips to the database. In rounds they cost a tevent
  alone 5 to 8 ms on threadripper, with a commit more; done by a unit of work that finds no one else numbering, they cost no
  commit, but lengthen each unit of work, and halve a single publisher's throughput where commits are cheap.
- **What it gives, measured:** three times batching's tevents a second on MySQL with durable commits when ten units of work
  publish to one receiver that doesn't handle them one at a time; 1.2 to 1.3 times on PostgreSQL and on MySQL's fastest
  commits.
- **The recommendation:** one more iteration, the numbering in one command, one round trip, before deciding.

## What limits it today

Each unit of work that publishes or sends exactly-once to a receiver advances that pair's counter row, in its own
transaction, just before it commits (`Outbox.SavesOfAUnitOfWork`, the `TheAdvanceOfTheCounterOf` upsert of each engine). The
row's lock is held through the commit, the commit's wait for the disk included. That is what makes the stream's order
the order the database committed, by construction. Its price:

- **The units of work that publish to one receiver commit one at a time.** Ten at once get no more through than one, and
  a database can't group their commits into one wait for the disk. On MySQL with commits that wait for the disk, that is
  one unit of work a commit's time: about 145 a second in the batching study's rounds.
- **A unit of work that publishes to several receivers holds all their counters through its commit,** so it lines up
  with every unit of work that publishes to any of them. Two that lock the same two counters in opposite orders deadlock,
  and one rolls back (the `todo:` in `Outbox.SavesOfAUnitOfWork.OnPrepare`).

Once delivery goes in batches, the first is a pair's limit whenever many units of work publish to one receiver at once,
such as a receiver that handles in `HandlingOrder.None`, or by key, fanning in.

## The design

### A unit of work writes its rows without a number

- It inserts the tessage's row and one dispatching row for each receiver, as today, with the dispatching rows' sequence
  number null. It touches no counter.
- The tessage row's generated id, which every engine allocates as the row is inserted, is the order in which the rows
  were written: call it the *write order*. A unit of work's tessages are written in the order it published and sent them.
- Once it has committed, its commit hook wakes the outbox's numbering.

### The outbox numbers what is committed

The outbox numbers rows in *rounds*: one transaction each, which

1. locks the outbox's numbering row, so that rounds run one after another, in this process and in any other of the
   endpoint's;
2. reads the *bound*: the highest write order among the committed rows that have no number and aren't stranded, whatever
   their receiver;
3. then, in a statement of its own, reads those rows whose write order is at most the bound, in write order, and a
   tessage's rows in the order of their receivers;
4. gives each row the next number of its receiver's stream, counting on from that pair's counter row, which only rounds
   lock now, and advances the counters;
5. commits.

It then hands each live stream the rows it numbered for that stream's receiver. A stream delivers what is numbered, as
today: lowest number first, one exchange at a time, alone or in batches, each delivery declaring the predecessor read from
the durable rows. A round runs

- **when a unit of work that wrote rows commits,** woken by its commit hook;
- **when a stream starts,** for what the endpoint's earlier processes left unnumbered. The stream registers for the rows
  rounds number from then on before it loads its backlog, the numbered rows not yet received, so it misses none: what was
  numbered before is in the backlog, and a row in both is queued once, by its number.

A commit hook sets a flag that the next round clears *before* it reads the bound, so a row whose hook arrives after a
round began gets another round. There is no timer and no polling: every committed row is numbered at the latest by the
round its own commit hook causes, or at the next start.

### A unit of work that finds no one numbering numbers itself

A round costs a tessage that finds everything idle one more commit, and the round trips of its statements: on
threadripper, 5 to 8 ms more for a tessage alone (Measured, below). So an asynchronous unit of work that has written its
rows tries to number them itself, in its own transaction, just before it commits:

1. it takes the outbox's numbering row's lock **only if no other transaction holds it** (`FOR UPDATE SKIP LOCKED` on MySQL
   and PostgreSQL, `READPAST` on SQL Server): it never waits for it;
2. if it got the lock, it numbers as a round does, steps 2 to 4, its own rows among the committed ones, and holds the lock
   through its commit. Once committed, its commit hook hands the streams what it numbered;
3. if it didn't, it leaves its rows to the next round, which its commit hook wakes.

When units of work publish one at a time, each numbers itself, and a tessage costs no commit more than today. When many
publish at once, one at a time holds the numbering's lock through its commit, the others leave their rows to the rounds,
and no unit of work waits for another. The guarantee holds as for a round: the unit of work numbers under the same lock,
reads its bound after it wrote its rows, and numbers nothing until it commits, since a rollback takes its numbers with it.
A synchronous unit of work, which commits as it prepares, leaves its rows to the rounds in the prototype.

### All of it in one command

Measured, the numbering's statements cost more than its commit wherever commits don't wait for a disk: five to nine round
trips to the database. So the third prototype does each numbering in one command:

- **A unit of work's:** the one command that writes its rows also tries the lock, and numbers, with the numbers worked out
  in the database: `ROW_NUMBER()` over each receiver's rows in write order, from its counter. A unit of work that finds no
  one numbering costs no round trip more than writing its rows did. A MySQL command passes values between its statements in
  user variables, which its connections then allow, and the rows it numbers in a temporary table.
- **A round's:** one command after the transaction's start. On PostgreSQL the wait for the lock is a statement of its own
  before the numbering's, since a statement reads from a snapshot taken as it starts, and the numbering's must start once the
  lock is held.
- **SQL Server:** a unit of work's reads skip the rows others hold locked (`READPAST`), so that it waits for no other unit of
  work, and a round's lock (`READCOMMITTEDLOCK`), so that it waits for a row in doubt. Skipping is right for uncommitted rows,
  not for a committed row that a stranding holds locked, which a unit of work would number after its own. Built for main, a
  unit of work that meets a locked row would leave its numbering to the round (a lock timeout of zero, caught), rather than
  skip the row.

**Why the outbox numbers, not each stream:** a stream that numbered its own rows when it got to them could number one of
two units of work that commit side by side before the other had committed, while another receiver's stream, numbering
later, found both committed and numbered them the other way. The two receivers would then get the two units of work in
opposite orders, which today's lock never allows. One sequence of rounds for the whole outbox gives every receiver the
same relative order.

### What it no longer needs

- **The counter's lock in the unit of work,** and with it the deadlock between units of work that publish to the same
  receivers in different orders.
- **The refusal of a tessage whose predecessor's commit hook runs late.** Today the stream may hold a tessage whose
  predecessor committed first but has not reached the queue yet: it posts it, is refused, and tries again. The stream
  now gets its rows from the rounds, which number only committed rows and hand them over in order, so it never holds a
  tessage before its predecessor.

## The guarantee, walked through

Exactly-once, in order, for each sender and receiver pair, by construction.

### The order the stream gives

Three facts, the first two by construction:

1. **Within a unit of work, publish order.** Its rows are written in that order, so their write orders follow it, and
   they commit together.
2. **Across units of work: if unit of work A committed before unit of work B wrote its rows, A's tessages come before
   B's.** In particular, B comes after every unit of work whose committed work it saw: a unit of work writes its rows
   only when its own work is done, as it prepares to commit or in the asynchronous step just before (publishing or
   sending after that throws), so everything its tessages could depend on was read before.
3. **Two units of work whose windows overlap,** each from writing its rows to its commit, **may come in either order.**
   Neither committed before the other wrote, so neither could have seen the other's work.
4. **Every receiver gets the tessages it shares with another in the same relative order,** by construction: rounds run
   one after another, each numbers in write order, and each row's number in its receiver's stream comes from the round
   that numbered it. Two tessages that one round numbered are in write order in every stream; of two that different rounds
   numbered, the earlier round's comes first in every stream.

The proof of 2. Write orders are allocated in increasing order as rows are inserted (below, per engine), and A's rows
were inserted before A committed, so before B's: A's write orders are lower than B's. Say a round gives B's rows their
numbers. They were among the rows of its step 3, so their write order is at most its bound. The bound is the write order
of a row that step 2 saw, so that row was inserted before step 2 ended; and its write order is at least B's, so it was
allocated no earlier than B's, which was after A committed. So A committed before step 2 ended, before step 3 began, and
step 3 sees every row committed before it began, on every engine at read committed. So A's rows were numbered by an
earlier round, or are among step 3's rows, below B's in write order, and numbered ahead of them. ∎

**The promise, worded precisely:** a receiver gets each tessage after every tessage its sender committed before the
tessage's unit of work wrote it, and after those its unit of work published or sent before it. Not "in commit order".

**Is it the same guarantee in substance?** Magnus's answer is yes (topic `cd8b924d57224c3692e905235eb0d17a`). What a
receiver can rely on is unchanged: a tessage never arrives before
anything its sender saw before sending it, and a sender that awaits one unit of work before it starts the next gets
them delivered in that order. What changes is only the order of units of work that ran side by side. Today the counter's
lock decides it, by whichever took the lock first, and then forces their commits into that order. With this design the
stream decides it, and their commits may be in the other order. The difference shows only to a third party that read the
sender's database between the two commits: it saw one unit of work's work without the other's, and the receiver may get
the other first. One such third party is the sender's own: its local observers (`ObserveTevents`) get tevents in the
order units of work took their places in the observation queues as they prepared, and today the counter's lock made that
the stream's order too. Two such units of work can't depend on each other, and a taggregate store's concurrency check
makes two that write the same taggregate one after the other: the second must have read the first's work, or it fails.

### No row is skipped

A row has no number until a round gives it one, and a round reads every committed row that has none, up to its bound. So a row whose unit of work commits late, after the outbox has numbered and even delivered rows written after it, is
numbered at the next round, after them, and delivered after them. By 3 above, that is a valid order: the late row and
the rows written after it overlapped, or the late row would have been visible to the round that numbered them.

### Exactly once: unchanged

The receiver is unchanged: it admits a tessage if its high-water mark equals the declared predecessor, answers one at
or below the mark as a duplicate, and refuses the rest. That rests on a number naming one tessage for good, so
**a number must be durable before the tessage is posted.** A round commits before it hands the streams what it
numbered, and the unique index on each pair's numbers stays. Were a delivered number lost, as when a sender crashes
before its round commits, the next round could give it to another tessage, and the receiver would take that one for a
duplicate and drop it.

- **The numberings themselves:** only numberings advance the counters, and each locks the outbox's numbering row first, so
  two run one after the other, as when two processes of an endpoint overlap during a hand-over. Each reads after it has
  the lock, so it numbers only what the other left unnumbered. A numbering locks the pairs' counters only once it holds the
  numbering row, so numberings never deadlock.
- **"Reads after it has the lock" is a rule each engine's statements must keep:** a read from a snapshot taken before the
  lock was held may not see the numbers its last holder gave, and number those rows again, so that one tessage is
  delivered at two numbers. A smoke run of the third prototype caught exactly that on PostgreSQL, where its unit of work
  tried the lock (`SKIP LOCKED`) inside the statement that numbered, whose snapshot was taken as it started: a holder that
  committed in between left it the lock and numbers it didn't see. The receiver's unique index on tessage ids refused the
  second copy, which stopped the receiver, loudly. The try is now a statement of its own. MySQL and SQL Server take the lock
  in a statement of its own, and read committed afresh in each statement after it.
- **Stranding:** a row whose type the receiver's advertisement renounced is stranded whether it has a number or not.
  A round skips stranded rows, so a row stranded before its round never gets a number, and leaves no hole. One stranded
  after its round is a hole that the declared predecessor crosses, as today. A round and a stranding of the same row lock
  it one after the other, and either order ends as one of those two. The reconciliation that strands reads the
  receiver's undelivered rows, numbered or not.
- **The refusal that carries the receiver's mark** (0.54.0-alpha): a number the receiver admitted is durable, so the
  sender's records and the receiver's still disagree only by what the sender didn't record as received, as today.

### The windows

- **A crash after a unit of work commits, before its rows are numbered:** they are committed and unnumbered, and the
  round that the first stream's start causes, at the endpoint's next start, numbers them.
- **A crash during a round:** it rolls back whole. Nothing it numbered was handed to a stream.
- **A crash after a round commits, before delivery:** the rows are numbered and not received, and the backlog loaded
  at the next start delivers them in number order: today's recovery.
- **A crash after the receiver admits, before the sender marks them received:** the backlog delivers them again, and the
  receiver answers them as duplicates: today's.
- **An answer lost:** as today, and as with batches.
- **An endpoint replaced mid-stream, by a hand-over to another process:** the old process ends its units of work and its
  streams before it lets go of the endpoint's process lock. The new process's first stream to start has a round number
  whatever the old one left unnumbered.
- **A connection replaced while its old stream still sends:** the new stream registers for the rounds' rows, and loads
  the backlog, numbered and not received, which holds whatever the old stream didn't deliver. The receiver decides each
  delivery of the two by its rule, as today.
- **A tommand bound to its receiver:** its dispatching row names that receiver, and its number is in that receiver's
  stream alone, which delivers it whenever that receiver next connects. A successor never gets it.
- **The stream to itself,** deferred tommands and `PublishAt`, doesn't use the outbox: it lines up on its admission row's
  lock in the endpoint's own inbox, and is unchanged by this design. It has the same limit, and can be lifted by a
  construction of its own, outlined below.
- **A commit hook runs only once the database has committed, so the round it causes sees the rows.** That is what
  makes every committed row numbered promptly, with no timer:
  - **On MySQL and PostgreSQL,** Compze's database transaction commits as the transaction's decision, in a single phase,
    before any participant is told the outcome (`DatabaseTransactionAsTheDecision`), and votes to roll back every
    distributed transaction. So a unit of work's commit hook runs after its rows are committed.
  - **On SQL Server,** SqlClient's own enlistment does the same, unless the application allows distributed transactions
    and one becomes distributed. Then the hook may run while the database still waits for the second phase, holding the
    rows' locks. The round reads its bound with a locking read (`READCOMMITTEDLOCK`, so also where the database reads
    committed from snapshots), which waits for a locked row in the pair's unnumbered rows. The row was inserted before its
    hook ran, so before the round began: the read reaches it, and waits until it is committed.

## How the stream finds committed, unnumbered rows

### What orders them: the write order, per engine

The proof above needs the write order allocated in increasing order across transactions, as rows are inserted. The
tessage row's generated id is that, on each engine:

- **MySQL:** an `AUTO_INCREMENT` column. In InnoDB's interleaved lock mode, the default since 8.0, its values are unique and
  monotonically increasing across concurrent inserts: the manual says so.
- **PostgreSQL:** an identity column, whose sequence has a cache of 1, the default, so `nextval` hands its values out in
  increasing order across sessions: the manual says so. A cache above 1 would break it.
- **SQL Server:** an `IDENTITY` column, whose values are handed out in memory under a spinlock as rows are inserted. Its
  documentation promises unique values, not increasing ones across transactions. A `rowversion` column on the tessage's row,
  which is never updated, is documented as a counter that increases, and would make the construction rest on a promise.

None of them is the commit order: a row may become visible after rows with higher ids. That is why a round reads a
bound first, and doesn't number past it.

### What the reads see

- **MySQL and PostgreSQL** at read committed read each statement from a snapshot taken as it starts: it sees every row
  committed before that, and none committed later.
- **SQL Server** at read committed reads without a snapshot, unless the database has `READ_COMMITTED_SNAPSHOT` on: a scan
  may pass where a row will be inserted, and see a row inserted after it. Reading the bound in a statement of its own
  first is what makes the construction hold there too. Both reads lock (`READCOMMITTEDLOCK`), whichever way the
  database reads committed, so that they wait for a row whose commit is in doubt, as above.
- **The unique index on a pair's numbers** stays. MySQL and PostgreSQL let it hold many nulls. SQL Server lets a unique
  constraint hold one null, so there it becomes a unique index filtered to rows that have a number.

### What a gap looks like

- **A row written and not yet committed** is invisible to the round. If its write order is below the bound, the rows
  numbered past it overlapped it, and it gets the next numbers once it commits.
- **A row rolled back** leaves no row at all: a gap in the write orders, never in the numbers.
- **The numbers have no gaps,** except where a row was stranded after it was numbered, which the declared predecessor
  crosses, as today.

### What it costs per tessage

- **The unit of work:** no counter's upsert, and on MySQL no read of the counter after it: one or two statements fewer for
  each receiver, and no lock to wait for.
- **The outbox, for each round:** the numbering row's lock, the two reads, the lock and update of each receiver's counter,
  an update of each row it numbers, and one commit. The reads find the unnumbered rows by an index of their own, and join
  each to its tessage's row for its write order: work in proportion to the rows numbered. Under load a round numbers what
  committed during the one before, so its commit is shared by many tessages, and it runs beside the streams' deliveries.
- **A tessage that finds everything idle:** one more commit on the sender before it is posted. On MySQL with commits that
  wait for the disk, that is one more wait for the disk in its latency.

## Alternatives weighed

- **The write order itself as the stream's position, with no numbering,** delivered only below a mark under which every
  row is final. The receiver's rule needs no change, since it admits by the declared predecessor, not by one more. But
  each engine needs a mark of its own: SQL Server's `MIN_ACTIVE_ROWVERSION()`, which any transaction writing a
  `rowversion` anywhere in the database holds back; elsewhere a lock that units of work share through their commit and
  the stream takes alone, which can starve the stream on PostgreSQL, whose shared row locks may overtake a waiting
  exclusive one. Rejected: a lock through the commit is still taken, and each engine's mark is a construction of its own.
- **A database sequence for each pair, taken without a lock:** a row that commits late has a number below rows already
  delivered, and the receiver takes it for a duplicate. Rejected: it loses tessages.
- **A counter for each key,** part 2 of [handling in order per key](handling-in-order-per-key.md): units of work that publish
  under one key would still commit one at a time. This design lifts the limit for every key at once.
- **Reading the database's own commit order,** from PostgreSQL's logical decoding, MySQL's binary log or SQL Server's change
  tracking: exact commit order with no lock, at the price of engine-specific replication features, their configuration
  and privileges. Rejected as far heavier than the gain.

## The stream to itself, in outline

The endpoint's sends to itself, deferred tommands and `PublishAt`'s tevents, line up the same way, on its inbox's admission
row, whose lock the sender holds through its commit while its tommand takes its place in the handling order. They don't use
the outbox, so lifting the outbox's lock leaves them as they are.

**The same lift for them,** not prototyped: a tommand takes its place in the handling order as its row is written, under
the coordinator's monitor, as now, but with no lock in the database; the handling order already waits for each place's
sender to commit or roll back before it dispatches what keeps its place behind it. The rows need no number from the
admission row, which no longer stands in for the order: the recovery scan already orders by the rows' generated ids. The
order kept is the outbox's: after every tommand whose sender committed before this one's wrote it.

**What it would cost:** the inbox's `AdmissionsOfAUnitOfWork` and the coordinator's `AdmissionOfATessageSentToItself`, the three
engines' `SaveTessageSentToItself` and the inbox schema's numbers for the endpoint's own rows, and specifications of the order
of tommands sent to the endpoint itself by units of work side by side. An increment of its own, smaller than the outbox's,
in the same release.

## How it fits delivery in batches and order per key

- **Batches:** a round gives each stream consecutive numbers for what it finds, and hands them over at once, so that run
  is the next batch: the stream sends up to the cap of it in one exchange. The batching design's gaps from commit hooks
  that run late go away; only stranding leaves holes. The receiver's rule for a batch is unchanged. The sender commits once
  for each exchange, to mark it received, as in the batching design, and once for each round of the numbering, which
  serves every stream. The two could share a commit: a round could mark received what the streams delivered meanwhile,
  as a marking need not be durable before the next exchange. Not prototyped.
- **Order per key:** handling per key, at the receiver, is unaffected. Delivery per key, part 2, was meant to keep units of work
  publishing under different keys from lining up on one counter; with no counter in the unit of work, nothing lines up.

## Measured

### How

- **Four builds,** all on main at `ee35675c6`: main itself; the batching prototype merged with main (branch
  `taking-the-sequence-baseline-batching`); the prototype, which adds the outbox's rounds to that (branch
  `taking-the-sequence-prototype` at `2fdad594a`); and *prototype 2*, which adds the unit of work that numbers itself when no
  one else is (`ca8abb2c5`). Main has no batches, so a fan-in gain could not show on it: the batching prototype is the
  baseline that matters.
- **The rounds:** `CounterLockStudyMeasurements`, on each branch: the throughput test's facts, each a round, with its units of
  work started together and awaited together, `Task.WhenAll(Select(...))`: ten units of work at once, `AsAdmitted` and
  `HandlingOrder.None`; one at a time; four pairs, each one at a time; and a tevent alone, published once the one before it
  was handled, 50 of them, for the latency. Each with `CommitDurability.Full`, as production's, and `Fastest`.
- **Where and when:** on threadripper, with nothing else running there, against its own database servers through its DbPool
  service, 2026-12-14 13:54 to 14:26: main, batching and the prototype in a first set, batching, the prototype and prototype
  2 in a second, each build twice an engine, alternating. Debug builds, Microsoft DI, named pipes. Threadripper's cores are
  about half as fast as Magnus's workstation's: compare its numbers with each other only.
- **What each cell is:** tevents handled a second, and in brackets what the Sender published a second, for each round, so two
  to four values a cell. Batching and the prototype were measured in both sets.

### MySQL, commits that wait for the disk

| | main | batching | prototype | prototype 2 |
|---|---|---|---|---|
| A tevent alone, ms | 13.6–13.8 | 13.5–13.8 | 21.6–22.4 | 14.2–14.4 |
| One at a time | 89–90 | 131–136 | 136–147 | 117–120 |
| Ten at once, `AsAdmitted` | 89–90 | 146–160 | 193–206 | 183–187 |
| Ten at once, `None` | 88–90 (162–169) | 180–188 (181–189) | 524–592 (803–979) | 566–593 (876–915) |
| Four pairs, in all | 224–232 | 358–391 | 332–358 | 333–349 |

### MySQL, the fastest commits

| | main | batching | prototype | prototype 2 |
|---|---|---|---|---|
| A tevent alone, ms | 6.8–7.0 | 6.8–8.0 | 11.8–13.7 | 9.4–9.7 |
| One at a time | 185–186 | 357–394 | 383–431 | 202–207 |
| Ten at once, `AsAdmitted` | 163–167 | 459–487 | 457–474 | 451–464 |
| Ten at once, `None` | 180–181 (626–628) | 532–564 (537–567) | 650–707 (2035–2537) | 660–674 (1733–1965) |
| Four pairs, in all | 521–534 | 758–802 | 970–1037 | 571–575 |

### PostgreSQL, commits that wait for the disk

| | main | batching | prototype | prototype 2 |
|---|---|---|---|---|
| A tevent alone, ms | 4.2–4.5 | 4.3–4.7 | 9.0–10.9 | 6.6–7.1 |
| One at a time | 374–376 | 463–554 | 640–691 | 214–237 |
| Ten at once, `AsAdmitted` | 327–353 | 685–746 | 704–797 | 533–540 |
| Ten at once, `None` | 352–359 (795–803) | 753–777 (755–783) | 926–1044 (2734–3428) | 1019–1024 (2529–3152) |
| Four pairs, in all | 874–894 | 1003–1137 | 943–1040 | 616–689 |

### PostgreSQL, the fastest commits

| | main | batching | prototype | prototype 2 |
|---|---|---|---|---|
| A tevent alone, ms | 3.6–3.8 | 3.9–5.0 | 7.0–9.3 | 5.6–5.8 |
| One at a time | 420–425 | 666–696 | 510–786 | 242–287 |
| Ten at once, `AsAdmitted` | 284–313 | 656–835 | 773–896 | 703–862 |
| Ten at once, `None` | 420–425 (986–996) | 784–820 (793–825) | 932–1040 (3474–3788) | 989–1021 (3133–3322) |
| Four pairs, in all | 765–856 | 1216–1259 | 1282–1501 | 651–723 |

### SQL Server

Both prototypes were slower than batching on SQL Server in every round but the publishing: ten at once with `None`
368–459 tevents a second against 694–724, one at a time 246–355 against 437–587, a tevent alone 9.5–12.5 ms against
5.0–6.5. The prototype's stream delivered in batches of about 60, each exchange taking about 190 ms, where batching's took
about 12 ms: something on SQL Server holds the exchange up, most likely a read that waits for a lock. A likely cause is
fixed on the branch, the predecessor read's use of the filtered index of positions; measuring it again waits for a place on
threadripper.

### What the numbers say

- **The gain is where the study expected it, and only there:** many units of work publishing to one receiver at once, and a
  receiver that doesn't handle them one at a time. On MySQL with commits that wait for the disk, ten at once with
  `HandlingOrder.None` get 3.1 times as many tevents through as batching alone, and 6.5 times as many as main: units of work
  that commit side by side share the waits for the disk. On PostgreSQL, whose commits here don't wait for the drive, and on
  MySQL's fastest commits, 1.2 to 1.3 times. The Sender publishes 3.5 to 5 times as fast everywhere.
- **With `AsAdmitted`, the receiver's one at a time handling is the limit,** so the gain is small: about 1.3 times on MySQL
  with durable commits, none elsewhere.
- **The prototype's cost is the latency of a tevent alone:** 5 to 8 ms more on threadripper, 1.6 times on MySQL with durable
  commits, twice on PostgreSQL: its round's commit, its seven to nine round trips to the database, and two hand-offs between
  threads. Throughput one at a time, and four pairs, stay within about 10% of batching's either way, and are better in some
  rounds.
- **Prototype 2 brings the latency back on MySQL with durable commits, 14.2 against 13.6 ms, but costs throughput where commits
  are cheap.** Each unit of work that numbers itself runs five to seven more statements before it commits, so a Sender
  publishing one at a time gets about half as many through on PostgreSQL and on MySQL's fastest commits, and four pairs lose
  a third to nearly half. With durable commits on MySQL it loses about 10%.
- **Round trips, not commits, are most of the cost** wherever commits don't wait for a disk. The numbering is five to eight
  statements, each a round trip: in one command each, a round, or a unit of work's numbering, would cost one round trip and the
  work of the statements. Not prototyped.

## What changes in the documents

The promise is worded as above wherever in-order delivery is described, and what describes the counter's lock goes:

- **`_docs/delivery-guarantees.md`,** the published page: its "In order" bullet says "in the order the sending
  transactions committed".
- **`dev_docs/tevent-delivery-model.md`,** its section "Ordering": the sender's sequence number from a counter row whose
  lock serializes the pair's commits, "so sequence order is commit order".
- **`dev_docs/storage.md`:** the counters table, whose lock "serializes the pair's commits", and the numbering row.
- **The code's own documentation:** the remarks of `Outbox.SavesOfAUnitOfWork`, the `IOutboxSqlLayer` members
  `SaveTessage`, `SaveTessageAsync` and `GetUndeliveredTessagesForEndpointAsync` ("which is commit order"), the stream's
  summary, and the schema comments of each engine ("sequence order is commit order").
- **Compze.Tessaging's changelog,** with the changed promise.

Unchanged: `_docs/observing-tevents.md`, whose local observers see tevents in the order their units of work committed,
and arrivals in the order they arrived.

## Recommendation

**Not as prototyped: one more iteration first.** The gain is real where the study expected it, three times batching's on
MySQL with durable commits when many units of work publish to one receiver, and the guarantee holds by construction, as
the delivery specifications confirm. But elsewhere the gain is 1.2 to 1.3 times, and either variant pays about as much in
round trips: a lone tevent's latency, or a single publisher's throughput.

- **The iteration:** each engine's numbering in one command, one round trip: a round's, and a unit of work's own. Measured
  again with the same rounds, SQL Server's with the predecessor read fixed.
- **Build it if** a tevent alone and a single publisher then stay within about 10% of batching's on every engine, with the
  fan-in gain kept.
- **Building it then:** after delivery in batches, as one release of Compze.Tessaging: the outbox's numbering, the units of
  work that number themselves, the stream to itself lifted the same way, the documents listed above, and specifications of
  the order kept and of a row committed late. The outbox's and the inbox's schemas change; there is no data to migrate.

## Decisions for Magnus

1. **Delivery in an order that is causal but not exactly the database's commit order:** the same guarantee in substance?
   Answered yes, on topic `cd8b924d57224c3692e905235eb0d17a`, with compze-owner-rep's two conditions, both met.
2. **One more iteration, the numbering in one command per engine, before deciding whether to build?** On topic
   `4c26e7b0e1f74102949fe29bd9273adc`. Recommended: yes.
