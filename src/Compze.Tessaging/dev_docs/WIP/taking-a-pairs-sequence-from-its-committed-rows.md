# Assigning sequence numbers to a pair's committed rows: design study

## Status

A design study, begun 2026-12-14 by the haigent taking-the-sequence-from-committed-rows, briefed by compze-owner-rep on
Magnus's yes on topic `e58f0b6da326407281e06f0da8623a86` ("Another tessaging performance study").

- **Built,** on Magnus's yes of 2026-12-15 on that topic: the rounds, prototype 1's design, on top of delivery in batches,
  on the branch `numbering-the-outbox-in-rounds`. SQL Server's slowdown came first, as agreed: see
  [SQL Server's slowdown, found](#sql-servers-slowdown-found).
- **One more iteration,** on Magnus's yes of 2026-12-16 on that topic, for the losses threadripper showed: SQL Server's with
  ten at once and `Unordered` was a cached plan, fixed; `Ordered`'s was the way the facts were measured. Measured with each fact
  in a process of its own, what remains lost is four pairs on PostgreSQL and SQL Server, 3 to 7%: see
  [the build, measured with each fact in a process of its own](#the-build-measured-with-each-fact-in-a-process-of-its-own).

- **Where it came from:** [delivering a pair's waiting tessages in batches](https://github.com/mlidbom/Compze/blob/in-order-per-key-design-study/src/Compze.Tessaging/dev_docs/WIP/delivering-a-pairs-waiting-tessages-in-batches.md)
  (topic `872c58eabf324e46ab959e76e564a287`) lifts the delivery stream's limit, and names the next one: a sender's units
  of work that publish to one receiver commit one at a time.
- **Done so far:** the design, and the guarantee walked through it. Magnus answered on topic
  `cd8b924d57224c3692e905235eb0d17a` that the order it preserves is the same guarantee in substance, with compze-owner-rep's
  two conditions, both met below: every receiver sees the tessages it shares with another in the same relative order,
  and the documents state the promise precisely. Build it only if the prototype's numbers are good.
- **The prototypes,** on branches that won't go to main: `taking-the-sequence-prototype-1-fixed`, numbering in rounds, and
  `taking-the-sequence-prototype`, which goes on to units of work that number themselves, in one command at last; and the
  baselines `taking-the-sequence-baseline-main` and `taking-the-sequence-baseline-batching`, each with the measurements' class.
  Measured on threadripper, below.
- **The recommendation,** below, put to Magnus on topic `4c26e7b0e1f74102949fe29bd9273adc`.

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
- **What it costs, measured:** a tevent alone waits 2 to 8 ms more on threadripper, for the round's commit and statements.
  No throughput is lost on MySQL or PostgreSQL. On SQL Server the prototype's stream delivered less than batching's, until
  the build found why: [SQL Server's slowdown, found](#sql-servers-slowdown-found).
- **What it gives, measured:** 3.2 times batching's tevents a second on MySQL with durable commits when ten units of work
  publish to one receiver that doesn't handle them one at a time; 1.3 times on PostgreSQL's; about as many with the fastest
  commits.
- **The recommendation:** build the rounds after delivery in batches, once SQL Server's slowdown is found and fixed. Not
  the units of work that number themselves, which halve a single publisher where commits are cheap.

## What limits it today

Each unit of work that publishes or sends exactly-once to a receiver advances that pair's counter row, in its own
transaction, just before it commits (`Outbox.UnitOfWorkBatch`, the `TheAdvanceOfTheCounterOf` upsert of each engine). The
row's lock is held through the commit, the commit's wait for the disk included. That is what makes the stream's order
the order the database committed, by construction. Its price:

- **The units of work that publish to one receiver commit one at a time.** Ten at once get no more through than one, and
  a database can't group their commits into one wait for the disk. On MySQL with commits that wait for the disk, that is
  one unit of work a commit's time: about 145 a second in the batching study's rounds.
- **A unit of work that publishes to several receivers holds all their counters through its commit,** so it lines up
  with every unit of work that publishes to any of them. Two that lock the same two counters in opposite orders deadlock,
  and one rolls back (the `todo:` in `Outbox.UnitOfWorkBatch.OnPrepare`).

Once delivery goes in batches, the first is a pair's limit whenever many units of work publish to one receiver at once,
such as a receiver that handles in `HandlingOrder.Unordered`, or by key, fanning in.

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

It then passes each live stream the rows it numbered for that stream's receiver. A stream delivers what is numbered, as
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
   through its commit. Once committed, its commit hook passes the streams what it numbered;
3. if it didn't, it leaves its rows to the next round, which its commit hook wakes.

When units of work publish one at a time, each numbers itself, and a tessage costs no commit more than today. When many
publish at once, one at a time holds the numbering's lock through its commit, the others leave their rows to the rounds,
and no unit of work waits for another. The guarantee holds as for a round: the unit of work numbers under the same lock,
reads its bound after it wrote its rows, and numbers nothing until it commits, since a rollback takes its numbers with it.
A synchronous unit of work, which commits as it prepares, leaves its rows to the rounds in the prototype.

### All of it in one command

Measured, the numbering's statements cost more than its commit wherever commits don't wait for a disk: five to nine round
trips to the database. So the third prototype does each numbering in one command:

- **A unit of work's:** the one command that writes its rows also tries to take the lock, and numbers, with the numbers worked out
  in the database: `ROW_NUMBER()` over each receiver's rows in write order, from its counter. A unit of work that finds no
  one numbering costs no round trip more than writing its rows did. A MySQL command passes values between its statements in
  user variables, which its connections then allow, and the rows it numbers in a temporary table.
- **A round's:** one command after the transaction's start. On PostgreSQL the wait for the lock is a statement of its own
  before the numbering's, since a statement reads from a snapshot taken as it starts, and the numbering's must start once the
  lock is held.
- **SQL Server:** a unit of work's reads skip the rows others hold locked (`READPAST`), so that it waits for no other unit of
  work, and a round's lock (`READCOMMITTEDLOCK`), so that it waits for a row in doubt. Skipping is right for uncommitted rows,
  not for a committed row that a stranding holds locked, which a unit of work would number after its own. Built for main, a
  unit of work that encounters a locked row would leave its numbering to the round (a lock timeout of zero, caught), rather than
  skip the row.

**Why the outbox numbers, not each stream:** a stream that numbered its own rows when it got to them could number one of
two units of work that commit side by side before the other had committed, while another receiver's stream, numbering
later, found both committed and numbered them the other way. The two receivers would then get the two units of work in
opposite orders, which today's lock never allows. One sequence of rounds for the whole outbox gives every receiver the
same relative order.

### What it no longer needs

- **The counter's lock in the unit of work,** and with it the deadlock between units of work that publish to the same
  receivers in different orders.
- **The rejection of a tessage whose predecessor's commit hook runs late.** Today the stream may hold a tessage whose
  predecessor committed first but has not reached the queue yet: the stream posts it, receives a rejection and retries. The stream
  now gets its rows from the rounds, which number only committed rows and pass them to the streams in order, so it never holds a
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

The receiver is unchanged: it admits a tessage if its high-water mark equals the declared predecessor, acknowledges one at
or below the mark as a duplicate, and rejects the rest. That rests on a number naming one tessage for good, so
**a number must be durable before the tessage is posted.** A round commits before it passes the streams what it
numbered, and the unique index on each pair's numbers stays. Were a delivered number lost, as when a sender crashes
before its round commits, the next round could give it to another tessage, and the receiver would take that one for a
duplicate and drop it.

- **The numberings themselves:** only numberings advance the counters, and each locks the outbox's numbering row first, so
  two run one after the other, as when two processes of an endpoint overlap during a handover. Each reads after it has
  the lock, so it numbers only what the other left unnumbered. A numbering locks the pairs' counters only once it holds the
  numbering row, so numberings never deadlock.
- **"Reads after it has the lock" is a rule each engine's statements must follow:** a read from a snapshot taken before the
  lock was held may not see the numbers its last holder gave, and number those rows again, so that one tessage is
  delivered at two numbers. A smoke run of the third prototype caught exactly that on PostgreSQL, where its unit of work
  tried to take the lock (`SKIP LOCKED`) inside the statement that numbered, whose snapshot was taken as it started: a holder that
  committed in between left it the lock and numbers it didn't see. The receiver's unique index on tessage ids rejected the
  second copy, which stopped the receiver, loudly. The lock attempt is now a statement of its own. MySQL and SQL Server take the lock
  in a statement of its own, and read committed afresh in each statement after it.
- **Stranding:** a row whose type the receiver's advertisement renounced is stranded whether it has a number or not.
  A round skips stranded rows, so a row stranded before its round never gets a number, and leaves no hole. One stranded
  after its round is a hole that the declared predecessor crosses, as today. A round and a stranding of the same row lock
  it one after the other, and either order ends as one of those two. The reconciliation that strands reads the
  receiver's undelivered rows, numbered or not.
- **The rejection that carries the receiver's mark** (0.54.0-alpha): a number the receiver admitted is durable, so the
  sender's records and the receiver's still disagree only by what the sender didn't record as received, as today.

### The windows

- **A crash after a unit of work commits, before its rows are numbered:** they are committed and unnumbered, and the
  round that the first stream's start causes, at the endpoint's next start, numbers them.
- **A crash during a round:** it rolls back whole. Nothing it numbered was passed to a stream.
- **A crash after a round commits, before delivery:** the rows are numbered and not received, and the backlog loaded
  at the next start delivers them in number order: today's recovery.
- **A crash after the receiver admits, before the sender marks them received:** the backlog delivers them again, and the
  receiver acknowledges them as duplicates: today's.
- **A lost acknowledgement:** as today, and as with batches.
- **An endpoint replaced mid-stream, by a handover to another process:** the old process ends its units of work and its
  streams before it releases the endpoint's process lock. The new process's first stream to start has a round number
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
    before any participant is notified of the outcome (`DatabaseTransactionAsTheDecision`), and votes to roll back every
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
- **PostgreSQL:** an identity column, whose sequence has a cache of 1, the default, so `nextval` returns its values in
  increasing order across sessions: the manual says so. A cache above 1 would break it.
- **SQL Server:** an `IDENTITY` column, whose values are allocated in memory under a spinlock as rows are inserted. Its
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
- **A counter for each key,** part 2 of [handling in order per key](../DONE/handling-in-order-per-key.md): units of work that publish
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
sender to commit or roll back before it dispatches later ordered tessages. The rows need no number from the
admission row, which no longer stands in for the order: the recovery scan already orders by the rows' generated ids. The
order preserved is the outbox's: after every tommand whose sender committed before this one's wrote it.

**What it would cost:** the inbox's `UnitOfWorkBatch` and the coordinator's `SelfSendAdmission`, the three
engines' `SaveSelfSentTessage` and the inbox schema's numbers for the endpoint's own rows, and specifications of the order
of tommands sent to the endpoint itself by units of work side by side. An increment of its own, smaller than the outbox's,
in the same release.

## How it fits delivery in batches and order per key

- **Batches:** a round gives each stream consecutive numbers for what it finds, and passes them to the stream at once, so that run
  is the next batch: the stream sends up to the cap of it in one exchange. The batching design's gaps from commit hooks
  that run late go away; only stranding leaves holes. The receiver's rule for a batch is unchanged. The sender commits once
  for each exchange, to mark it received, as in the batching design, and once for each round of the numbering, which
  serves every stream. The two could share a commit: a round could mark received what the streams delivered meanwhile,
  as a marking need not be durable before the next exchange. Not prototyped.
- **Order per key:** handling per key, at the receiver, is unaffected. Delivery per key, part 2, was meant to prevent units of work
  publishing under different keys from lining up on one counter; with no counter in the unit of work, nothing lines up.

## Measured

### How

- **The builds,** all on main at `ee35675c6`:
  - main itself;
  - *batching*, the batching prototype merged with main (branch `taking-the-sequence-baseline-batching`), the baseline that
    matters, since main has no batches for a fan-in gain to show in;
  - *prototype 1*, batching with the outbox's rounds (branch `taking-the-sequence-prototype-1-fixed`, `881ce1cbc`);
  - *prototype 2*, which adds the unit of work that numbers itself, in five to seven statements (`ca8abb2c5`);
  - *prototype 3*, which does both numberings in one command each (branch `taking-the-sequence-prototype`, `289193126`, and
    `8a53c8086` for SQL Server).
- **The rounds:** `CounterLockStudyMeasurements`, on each branch: the throughput test's facts, each a round, with its units of
  work started together and awaited together, `Task.WhenAll(Select(...))`: ten units of work at once, `Ordered` and
  `HandlingOrder.Unordered`; one at a time; four pairs, each one at a time; and a tevent alone, published once the one before it
  was handled, 50 of them, for the latency. Each with `CommitDurability.Full`, as production's, and `Fastest`.
- **Where and when:** on threadripper, with nothing else running there, against its own database servers through its DbPool
  service, 2026-12-14 in four sets from 13:54 to 15:39, each build twice an engine within a set, alternating. Below, main's
  numbers are from the first set and the others' from the last two. Debug builds, Microsoft DI, named pipes. Threadripper's
  cores are about half as fast as Magnus's workstation's: compare its numbers with each other only.
- **Each cell:** tevents handled a second over the rounds, and, for ten at once with `Unordered`, in brackets what the Sender
  published a second.

### MySQL, commits that wait for the disk

| | main | batching | prototype 1 | prototype 3 |
|---|---|---|---|---|
| A tevent alone, ms | 13.6–13.8 | 13.6–13.7 | 21.2–21.8 | 14.4–15.0 |
| One at a time | 89–90 | 131–143 | 142–147 | 125–126 |
| Ten at once, `Ordered` | 89–90 | 155–156 | 202 | 181–196 |
| Ten at once, `Unordered` | 88–90 (162–169) | 188–190 (189–192) | 600–623 (959–1110) | 532–576 (807–835) |
| Four pairs, in all | 224–232 | 353–368 | 376–390 | 331–337 |

### MySQL, the fastest commits

| | main | batching | prototype 1 | prototype 3 |
|---|---|---|---|---|
| A tevent alone, ms | 6.8–7.0 | 6.8–8.7 | 10.9 | 8.6–8.7 |
| One at a time | 185–186 | 389–390 | 450–455 | 193–194 |
| Ten at once, `Ordered` | 163–167 | 453–479 | 427–471 | 456–463 |
| Ten at once, `Unordered` | 180–181 (626–628) | 562–571 (566–576) | 585–596 (2277–2311) | 663–689 (1414–1604) |
| Four pairs, in all | 521–534 | 769–812 | 965–1006 | 585–624 |

### PostgreSQL, commits that wait for the disk

| | main | batching | prototype 1 | prototype 3 |
|---|---|---|---|---|
| A tevent alone, ms | 4.2–4.5 | 4.5–4.8 | 9.7–10.4 | 7.8 |
| One at a time | 374–376 | 463–535 | 520–534 | 243–247 |
| Ten at once, `Ordered` | 327–353 | 688–732 | 708–752 | 672–766 |
| Ten at once, `Unordered` | 352–359 (795–803) | 758–774 (760–776) | 960–1012 (3241–3582) | 907–931 (1556–1626) |
| Four pairs, in all | 874–894 | 1046–1050 | 1245–1325 | 638–654 |

### PostgreSQL, the fastest commits

| | main | batching | prototype 1 | prototype 3 |
|---|---|---|---|---|
| A tevent alone, ms | 3.6–3.8 | 4.4–5.1 | 7.1–8.4 | 6.3–7.3 |
| One at a time | 420–425 | 656–687 | 751–770 | 225–229 |
| Ten at once, `Ordered` | 284–313 | 750–825 | 685–744 | 686–731 |
| Ten at once, `Unordered` | 420–425 (986–996) | 791–857 (795–863) | 760–789 (2841–2935) | 954–961 (1523–1641) |
| Four pairs, in all | 765–856 | 1199–1254 | 1386–1406 | 647–722 |

In the set before, prototype 1 got 932–1044 with ten at once and `Unordered` against batching's 784–820: between the sets, read
differences there of about 20% as noise.

### SQL Server, commits that wait for the disk

| | main | batching | prototype 1 | prototype 3 |
|---|---|---|---|---|
| A tevent alone, ms | 5.7–6.3 | 6.2–6.8 | 10.1–11.1 | 8.4–9.1 |
| One at a time | 255–262 | 430–446 | 323–345 | 177–181 |
| Ten at once, `Ordered` | 257–260 | 531–535 | 388–415 | 432–476 |
| Ten at once, `Unordered` | 228–273 | 694–707 | 367–466 | 565–584 |
| Four pairs, in all | 721–741 | 1056–1061 | 699 | 381–388 |

### SQL Server, the fastest commits

| | main | batching | prototype 1 | prototype 3 |
|---|---|---|---|---|
| A tevent alone, ms | 5.2–6.5 | 5.5–5.7 | 8.3–9.3 | 7.9–9.2 |
| One at a time | 312–316 | 567–589 | 327–424 | 157–159 |
| Ten at once, `Ordered` | 251–263 | 568–578 | 339–349 | 531–559 |
| Ten at once, `Unordered` | 315–320 | 714–719 | 331–549 | 569–577 |
| Four pairs, in all | 667–716 | 1151–1183 | 649–758 | 365–492 |

### What the numbers say

- **Prototype 1, the rounds, loses no throughput on MySQL or PostgreSQL,** and gains where the study expected: ten units of
  work at once with `Unordered` get 3.2 times batching's tevents through on MySQL with durable commits, 1.3 times on PostgreSQL's,
  and about as many with the fastest commits. One at a time, four pairs and `Ordered` are as with batching, within the
  rounds' spread, or better: four pairs 5 to 25% better. The Sender publishes 3.5 to 5 times as fast.
- **Its cost is a tevent alone's latency:** 2 to 8 ms more on threadripper, the round's commit and its statements. With
  durable commits on MySQL, 21.5 ms against 13.6.
- **A unit of work that numbers itself, prototypes 2 and 3, halves a single publisher's throughput** on PostgreSQL and with
  MySQL's fastest commits, also in one command: it is the numbering's work in the database, within each unit of work, not the
  round trips. It brings a lone tevent's latency back, but that is the wrong trade.
- **On SQL Server both prototypes deliver less than batching:** prototype 1 a quarter to two fifths less one at a time, and
  a quarter to a half less with ten at once. Its stream delivers batches of 60 to 80 slowly, where batching's are of 5 to 7. Not understood yet:
  something in the prototypes blocks the stream's exchanges on SQL Server. CI found one such thing in prototype 3, a
  deadlock between the stream's marking and the numbering's update, which scanned the rows; fixed, by seeking them.

### What CI says

The whole suite ran in CI on each prototype, every combination, Linux and Windows:

- **Prototype 1** (run 49292307114, `2fdad594a`): every delivery specification passes. Two specifications fail by design:
  `Given_a_tommand_its_receiver_handled_that_its_sender_has_not_marked_as_received` reads the sequence numbers the outbox's
  save returned, which it no longer does; `When_an_async_unit_of_work_publishes_while_another_that_published_to_the_same_receiver_is_held_in_its_commit`
  pins the very wait this removes, and failed in one job.
- **Prototype 3** (run 49306435505, `289193126`): the same, and on SQL Server the deadlock above, which fails the throughput
  tests there. Fixed since, not run again.

### SQL Server's slowdown, found

The build's first step, 2026-12-15, on this workstation's servers, with timings of each step of the rounds and the stream:

- **The rounds were slow on SQL Server alone:** 117 ms each, for 143 rows on average, against 1.6 ms for 2.3 rows on
  PostgreSQL. The stream waited for them, and then delivered what a round had numbered in large batches: the 60 to 80 a
  batch that prototype 1 showed on threadripper.
- **Why:** a round numbered a receiver's rows with one `UPDATE` per row, in one command. Each count of rows was a command
  text of its own, which SQL Server compiled before it ran it, so nearly every round compiled anew: a statement compiled
  for each row. PostgreSQL's update joined an array of the numbers, and MySQL compiles nothing ahead.
- **The fix:** one `UPDATE` that joins `OPENJSON` of the numbers, whatever their count: one text, compiled once. Rounds
  then took 25 ms for 144 rows, or 3.8 ms for 7.
- **Measured here, tevents handled a second, the fastest commits:**

  | | main | the rounds, before | the rounds, fixed |
  |---|---|---|---|
  | One at a time | 1,220 | 824 | 1,452 |
  | Ten at once, `Unordered` | 1,477 | 929 | 1,635 |

### The build, measured on threadripper

2026-12-15, `5c356aa1b` against main at `047775fd0` (delivery in batches released), two rounds each, nothing else running:
tevents handled a second, the rounds against main, the mean of the rounds; and a lone tevent's median latency.

| | MySQL, durable | MySQL, fastest | PostgreSQL, durable | PostgreSQL, fastest | SQL Server, durable | SQL Server, fastest |
|---|---|---|---|---|---|---|
| One at a time | 151 / 141 | 463 / 388 | 698 / 489 | 824 / 773 | 560 / 393 | 643 / 587 |
| Ten at once, `Ordered` | 198 / 161 | 378 / 412 | 681 / 719 | 612 / 775 | 545 / 547 | 469 / 531 |
| Ten at once, `Unordered` | 515 / 190 | 682 / 600 | 830 / 761 | 1,078 / 943 | 548 / 717 | 437 / 737 |
| Four pairs, in all | 402 / 420 | 1,029 / 977 | 1,327 / 1,430 | 1,542 / 1,708 | 1,203 / 1,272 | 1,374 / 1,379 |
| A tevent alone, ms | 19.6 / 13.3 | 11.0 / 6.6 | 8.4 / 5.3 | 7.4 / 4.0 | 9.7 / 6.1 | 8.6 / 5.2 |

- **Gains:** one at a time on every engine, 7 to 43%; ten at once with `Unordered` on MySQL and PostgreSQL, from 9% to 2.7 times.
- **Losses:** ten at once with `Unordered` on SQL Server, 24 to 41%; ten at once with `Ordered` and the fastest commits,
  8 to 21%; four pairs on PostgreSQL, 7 to 10%.
- **What is known of the losses:** the rounds cost a few percent of the time. The senders outrun the stream, which then
  delivers batches of about 80 where main's are small. A receiver that handles one at a time does worse with them: capped
  at 10, `Ordered` came back to main's level on this workstation. SQL Server with `Unordered` did not. On this workstation
  the same fact varies by up to 40% between runs, so only threadripper's numbers decide.

### SQL Server's loss with ten at once, found

2026-12-16, on threadripper, with each step of the rounds, the stream and the receiver's handling attempts timed, and a timeline of
each:

- **A plan SQL Server cached while the tables were small.** The numbering's update was compiled as a scan of the
  dispatching table for each row it numbered, and SQL Server reused that plan as the table grew: a round of 500 took
  1.4 s, 2 to 3 ms a row, and the rounds, not the stream, set the pace: 390 tevents a second against main's 600. Whether
  a run got that plan depended on the database DbPool lent it, so the same fact measured 384 one run and 489 the next.
  The round's two reads had plans of the same kind: they scanned the whole dispatching table, numbered rows included,
  and waited for the rows the stream was marking as received.
- **The fix,** `36117147a`: the update seeks each row (`FORCESEEK`); the reads go through the index of the unnumbered rows
  and seek each one's tessage (an index hint and a loop join); that index holds its filter's column, so that they need no
  lookups. CI passed on it (run 49685238480).
- **Measured again,** 2026-12-16 01:38-01:47, as above: ten at once with `Unordered` on SQL Server, 778 against main's 740 with
  the fastest commits, 686 against 710 with durable ones. The loss is gone.

### `Ordered`'s loss, found: the way the facts were measured

- **All ten facts ran in one test process, one after another, in an order of xUnit's that differs between the two builds'
  assemblies.** A fact measured its receiver's handling attempts up to half as slow again when facts had run before it in the same
  process, in ways no warmup removed: neither a tenth of a round first, nor a round of a thousand tevents before the first
  fact. The rounds' build ran ten at once with `Ordered` first, main's ran it second, and its handling attempts measured 1.8 ms on
  PostgreSQL against main's 1.0 to 1.4.
- **Each fact in a process of its own,** both builds alike, three rounds alternating (2026-12-16 02:28-02:38): the rounds'
  handling attempts are as fast as main's or faster on every engine, and `Ordered` gains everywhere, tevents handled a second:

  | Ten at once, `Ordered` | MySQL | PostgreSQL | SQL Server |
  |---|---|---|---|
  | Durable commits | 201 / 161 | 629 / 603 | 471 / 453 |
  | The fastest commits | 416 / 403 | 705 / 687 | 520 / 488 |

  The rounds against main, each the mean of three; the rounds vary by 3% at most between runs, where the facts measured
  together varied by up to 40%.
- **Large batches cost the receiver nothing measurable.** The rounds deliver batches of about 90 where main's are about 15,
  and the receiver's handling attempts take as long. What a large batch does cost is its wait to be admitted before its first tessage
  can be handled: about 100 ms once, at the start of a burst, on threadripper.

### The build, measured with each fact in a process of its own

2026-12-16 02:28-03:06 on threadripper, nothing else running there: the rounds at `70b71b759` (`d4d94c5b7`'s code, with the
measurements and step timings of branch `rounds-measured`) against main at `047775fd0` (branch `rounds-baseline-diagnosis`,
the same measurements). Each fact in a test process of its own, which first runs a round of 1,000 tevents ten at once, and
each fact a tenth of its round, before measuring; the builds alternating, two rounds each, three for `Ordered`. Tevents
handled a second, the rounds against main, the mean of the rounds; and a lone tevent's median latency in ms.

**Commits that wait for the disk:**

| | MySQL | PostgreSQL | SQL Server |
|---|---|---|---|
| One at a time | 151 / 154 (-2%) | 492 / 446 (+10%) | 470 / 427 (+10%) |
| Ten at once, `Ordered` | 201 / 161 (+25%) | 629 / 603 (+4%) | 471 / 453 (+4%) |
| Ten at once, `Unordered` | 496 / 196 (2.5 times) | 878 / 670 (+31%) | 608 / 592 (+3%) |
| Four pairs, in all | 408 / 421 (-3%) | 1,054 / 1,138 (-7%) | 1,034 / 1,060 (-3%) |
| A tevent alone, ms | 20.7 / 14.8 | 9.7 / 5.9 | 11.0 / 7.1 |

**The fastest commits:**

| | MySQL | PostgreSQL | SQL Server |
|---|---|---|---|
| One at a time | 393 / 340 (+16%) | 560 / 530 (+6%) | 467 / 458 (+2%) |
| Ten at once, `Ordered` | 416 / 403 (+3%) | 705 / 687 (+3%) | 520 / 488 (+7%) |
| Ten at once, `Unordered` | 599 / 499 (+20%) | 880 / 758 (+16%) | 678 / 602 (+13%) |
| Four pairs, in all | 860 / 790 (+9%) | 1,194 / 1,283 (-7%) | 1,114 / 1,160 (-4%) |
| A tevent alone, ms | 14.3 / 9.1 | 9.3 / 5.4 | 11.1 / 6.7 |

- **Gains:** ten at once, with either handling order, on every engine, up to 2.5 times main with MySQL's durable commits; one
  at a time on every engine but MySQL's durable commits, where the 2% is within what the runs vary by.
- **What is lost: four pairs, 3 to 7% on PostgreSQL and SQL Server.** Four endpoints that each publish one unit of work at a
  time, to receivers of their own, all on one database server. Each sender's round of numbering is a transaction of its
  own, about six statements and a commit for every three tevents, and with eight databases on one server those extra
  statements slow every other: a receiver's handling attempt took 2.6 ms against main's 2.3 on PostgreSQL. A round that did its work in
  fewer statements would shrink this, not remove it: the extra commit is the design's.
- **A lone tevent** waits 4 to 6 ms longer, the round's statements and commit.

## Recommendation

**Build the rounds, prototype 1's design, after delivery in batches, once SQL Server's slowdown is understood and fixed.**
Measured against the gate compze-owner-rep proposed on topic `4c26e7b0e1f74102949fe29bd9273adc` after Magnus's remark there,
no throughput lost and a lone tevent's latency counted in milliseconds, it passes on MySQL and PostgreSQL, and fails on SQL
Server.

- **What it gives:** many units of work publishing to one receiver commit side by side: 3.2 times batching's tevents a second
  on MySQL with durable commits, 1.3 times on PostgreSQL's, with the receiver not handling them one at a time. A sender's
  units of work never wait for each other's commits, and the deadlock between units of work that publish to the same
  receivers in different orders goes away.
- **What it costs:** a tevent alone waits 2 to 8 ms more, on threadripper, for the round's commit and statements; a round in
  one command, as prototype 3's is, would cut the statements' share, not measured alone. The promise of in-order delivery is
  worded anew, as above, in the documents listed.
- **Not the units of work that number themselves:** they halve a single publisher on PostgreSQL and with MySQL's fastest
  commits.
- **SQL Server first:** the build's first increment finds why the stream delivers less with the rounds there, and stops the
  build if SQL Server can't reach batching's throughput.
- **Building it then:** one release of Compze.Tessaging after the batching release: the outbox's rounds, the stream to itself
  lifted the same way, the documents listed, and specifications of the order preserved, of a row committed late, and of a
  numbering's reads after its lock. The outbox's and the inbox's schemas change; there is no data to migrate.

## Decisions for Magnus

1. **Delivery in an order that is causal but not exactly the database's commit order:** the same guarantee in substance?
   Answered yes, on topic `cd8b924d57224c3692e905235eb0d17a`, with compze-owner-rep's two conditions, both met.
2. **One more iteration, the numbering in one command:** compze-owner-rep said yes, on topic `4c26e7b0e1f74102949fe29bd9273adc`.
   Magnus questioned a gate of 10% on a lone tevent's latency there, and compze-owner-rep proposed instead: no throughput lost,
   and the latency counted in milliseconds.
3. **Build the rounds after delivery in batches, SQL Server's slowdown found and fixed first?** On topic
   `4c26e7b0e1f74102949fe29bd9273adc`. Recommended: yes.
