# Taking a pair's sequence from its committed rows: design study

## Status

A design study, begun 2026-12-14 by the haigent taking-the-sequence-from-committed-rows, briefed by compze-owner-rep on
Magnus's yes on topic `e58f0b6da326407281e06f0da8623a86` ("Another tessaging performance study"). Nothing of it is built on
main, and nothing is built beyond a prototype without Magnus's go on the design.

- **Where it came from:** [delivering a pair's waiting tessages in batches](https://github.com/mlidbom/Compze/blob/in-order-per-key-design-study/src/Compze.Tessaging/dev_docs/WIP/delivering-a-pairs-waiting-tessages-in-batches.md)
  (topic `872c58eabf324e46ab959e76e564a287`) lifts the delivery stream's limit, and names the next one: a sender's units
  of work that publish to one receiver commit one at a time.
- **Done so far:** the design, and the guarantee walked through it. Measuring a prototype comes next.

## The headline

A unit of work writes its outbox rows with no sequence number, and takes no lock for them. The pair's delivery stream
numbers the committed rows itself, in the order they were written, in the transaction in which it marks the previous
exchange received. Nothing a unit of work holds waits for another's commit, so units of work that publish to one receiver
commit side by side, and the database can group their waits for the disk.

- **The guarantee:** exactly-once is unchanged, by today's constructions: a number, once delivered, names one tessage for
  good. The order is the same in substance, by construction: a unit of work's tessages come after those of every unit of
  work that committed before it wrote its own, so after everything it could have seen. A row that commits late is never
  skipped: it has no number until the stream gives it one, after everything numbered before.
- **What it gives up:** delivery in exactly the order the sender's database committed. Two units of work whose commits
  overlap, so that neither could see the other's work, may be delivered in either order. Today the counter's lock makes
  their commits not overlap.
- **What it costs:** a tessage that finds the stream idle waits for one more commit on the sender, the numbering, before
  it is posted. Under load the numbering shares the commit that marks the previous exchange received, so it costs no
  commit of its own.
- **What it gives:** not yet measured.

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
- Once it has committed, its commit hook hands each tessage to the live connection of each receiver, as today, but with
  no number: the connection keeps it until the stream numbers it, and wakes the stream.

### The stream numbers what is committed

The stream numbers rows in a *numbering*: one transaction, which

1. locks the pair's counter row, which now only numberings take;
2. marks received the tessages the previous exchange delivered, if any: today a transaction of its own;
3. reads the *bound*: the highest write order among the pair's committed rows that have no number and aren't stranded;
4. then, in a statement of its own, reads those rows whose write order is at most the bound, in write order;
5. gives them the next numbers, counting on from the counter, and advances the counter;
6. commits.

It then delivers what is numbered, as today: lowest number first, one exchange at a time, alone or in batches, each
delivery declaring the predecessor read from the durable rows. A numbering runs

- **when the stream starts,** before it loads its backlog: whatever committed while no stream ran gets its numbers then;
- **after each delivered exchange,** in the transaction that marks it received;
- **when the stream is idle and woken** by a commit hook.

A commit hook that arrives sets a flag that the next numbering clears *before* it reads the bound, so a row whose hook
arrives after a numbering began gets another numbering. There is no timer and no polling: every committed row is
numbered at the latest by the numbering its own commit hook causes, or at the next start.

### What it no longer needs

- **The counter's lock in the unit of work,** and with it the deadlock between units of work that publish to the same
  receivers in different orders.
- **The refusal of a tessage whose predecessor's commit hook runs late.** Today the stream may hold a tessage whose
  predecessor committed first but has not reached the queue yet: it posts it, is refused, and tries again. The stream
  now delivers only what it numbered from the committed rows, so it never holds a tessage before its predecessor.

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

The proof of 2. Write orders are allocated in increasing order as rows are inserted (below, per engine), and A's rows
were inserted before A committed, so before B's: A's write orders are lower than B's. Say a numbering gives B's rows
their numbers. They were among the rows of its step 4, so their write order is at most its bound. The bound is the write
order of a row that step 3 saw, so that row was inserted before step 3 ended; and its write order is at least B's, so it
was allocated no earlier than B's, which was after A committed. So A committed before step 3 ended, before step 4 began,
and step 4 sees every row committed before it began, on every engine at read committed. So A's rows were numbered
before, or are among step 4's rows, below B's in write order, and numbered ahead of them. ∎

**Is it the same guarantee in substance?** What a receiver can rely on is unchanged: a tessage never arrives before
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

A row has no number until a numbering gives it one, and a numbering reads every committed row that has none, up to its
bound. So a row whose unit of work commits late, after the stream has numbered and even delivered rows written after it,
is numbered at the next numbering, after them, and delivered after them. By 3 above, that is a valid order: the late row
and the rows written after it overlapped, or the late row would have been visible to the numbering that numbered them.

### Exactly once: unchanged

The receiver is unchanged: it admits a tessage if its high-water mark equals the declared predecessor, answers one at
or below the mark as a duplicate, and refuses the rest. That rests on a number naming one tessage for good, so
**a number must be durable before the tessage is posted.** The numbering commits before the stream posts what it
numbered, and the unique index on each pair's numbers stays. Were a delivered number lost, as when a sender crashes
before its numbering commits, the next numbering could give it to another tessage, and the receiver would take that one
for a duplicate and drop it.

- **The numbering itself:** only numberings advance the counter, and each locks the counter's row first, so two numberings
  of one pair run one after the other: two streams of a pair during a connection's replacement, or two processes of an
  endpoint during a hand-over. Each reads after it has the lock, so it numbers only what the other left unnumbered.
- **Stranding:** a row whose type the receiver's advertisement renounced is stranded whether it has a number or not.
  A numbering skips stranded rows, so a row stranded before its numbering never gets one, and leaves no hole. One
  stranded after its numbering is a hole that the declared predecessor crosses, as today. A numbering and a stranding of
  the same row lock it one after the other, and either order ends as one of those two.
- **The refusal that carries the receiver's mark** (0.54.0-alpha): a number the receiver admitted is durable, so the
  sender's records and the receiver's still disagree only by what the sender didn't record as received, as today.

### The windows

- **A crash after a unit of work commits, before its rows are numbered:** they are committed and unnumbered, and the
  numbering at the stream's next start numbers them.
- **A crash during a numbering:** it rolls back whole, marks included. Nothing it numbered was posted.
- **A crash after a numbering commits, before delivery:** the rows are numbered and not received, and the backlog loaded
  at the next start delivers them in number order: today's recovery.
- **A crash after the receiver admits, before the sender marks them received:** the backlog delivers them again, and the
  receiver answers them as duplicates: today's.
- **An answer lost:** as today, and as with batches.
- **An endpoint replaced mid-stream, by a hand-over to another process:** the old process ends its units of work and its
  streams before it lets go of the endpoint's process lock. The new process's streams number at their start whatever the
  old one left unnumbered.
- **A connection replaced while its old stream still sends:** both streams number under the counter's lock, and the
  receiver decides each delivery by its rule, as today.
- **A tommand bound to its receiver:** its dispatching row names that receiver, so only that receiver's stream numbers
  it, whenever that receiver next connects. A successor never gets it.
- **The stream to itself,** deferred tommands and `PublishAt`, doesn't use the outbox: it lines up on its admission row's
  lock in the endpoint's own inbox, and is unchanged by this design. It has the same limit, and can be lifted by a
  construction of its own, outlined below.
- **A commit hook runs only once the database has committed, so the numbering it causes sees the rows.** That is what
  makes every committed row numbered promptly, with no timer:
  - **On MySQL and PostgreSQL,** Compze's database transaction commits as the transaction's decision, in a single phase,
    before any participant is told the outcome (`DatabaseTransactionAsTheDecision`), and votes to roll back every
    distributed transaction. So a unit of work's commit hook runs after its rows are committed.
  - **On SQL Server,** SqlClient's own enlistment does the same, unless the application allows distributed transactions
    and one becomes distributed. Then the hook may run while the database still waits for the second phase, holding the
    rows' locks. The numbering reads its bound with a locking read (`READCOMMITTEDLOCK`, so also where the database reads
    committed from snapshots), which waits for a locked row in the pair's unnumbered rows. The row was inserted before its
    hook ran, so before the numbering began: the read reaches it, and waits until it is committed.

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

None of them is the commit order: a row may become visible after rows with higher ids. That is why the numbering reads
a bound first, and doesn't number past it.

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

- **A row written and not yet committed** is invisible to the numbering. If its write order is below the bound, the rows
  numbered past it overlapped it, and it gets the next numbers once it commits.
- **A row rolled back** leaves no row at all: a gap in the write orders, never in the numbers.
- **The numbers have no gaps,** except where a row was stranded after it was numbered, which the declared predecessor
  crosses, as today.

### What it costs per tessage

- **The unit of work:** no counter's upsert, and on MySQL no read of the counter after it: one or two statements fewer for
  each receiver, and no lock to wait for.
- **The stream, for each numbering:** the counter's lock, the two reads, an update of each row it numbers, and the
  counter's update, in the transaction that marks the previous exchange received. The reads find the unnumbered rows by
  the index on the pair's numbers, and join each to its tessage's row for its write order: work in proportion to the rows
  numbered.
- **A tessage that finds the stream idle:** one more commit on the sender before it is posted. On MySQL with commits that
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

The endpoint's sends to itself line up the same way, on its inbox's admission row, whose lock the sender holds through its
commit while its tommand takes its place in the handling order. The same lift would take the place in the handling order
in the order the rows are written, under the coordinator's monitor, and let the handling order wait, as it does today, for
each place's sender to commit or roll back before what keeps its place behind it is dispatched. The admission row would
then only number the rows, or the rows would need no number. Not part of this study's prototype: a study of its own if
the outbox's lift is built.

## How it fits delivery in batches and order per key

- **Batches:** a numbering gives consecutive numbers to what it finds, and that run is the next batch: the stream sends up to
  the cap of it in one exchange. The batching design's gaps from commit hooks that run late go away; only stranding leaves
  holes. The receiver's rule for a batch is unchanged. Marking a batch received and numbering the next is one transaction,
  so the sender commits once for each exchange, as in the batching design.
- **Order per key:** handling per key, at the receiver, is unaffected. Delivery per key, part 2, was meant to keep units of work
  publishing under different keys from lining up on one counter; with no counter in the unit of work, nothing lines up.

## Measured

Not yet. The plan: a prototype on a branch that won't go to main, built on the batching prototype merged with main. The
throughput test's rounds of ten units of work at once, `AsAdmitted` and `HandlingOrder.None`, and of four pairs, each with
`Task.WhenAll(Select(...))` as the test has them, on MySQL, PostgreSQL and SQL Server, with `CommitDurability.Full` and
`Fastest`, against main and against the batching prototype at the same commit, in the same machine conditions. Also a tessage
alone, for the numbering's latency.

## Decisions for Magnus

1. **Delivery in an order that is causal but not exactly the database's commit order,** as above: the same guarantee in
   substance? On topic, with the study's recommendation once measured.
