# How the outbox numbers each pair's tessages

A unit of work writes its outbox rows with no sequence number, and takes no lock for them. The outbox numbers the
committed rows itself, round by round, in the order they were written, and each delivery stream delivers its own rows in
that order. Nothing a unit of work holds waits for another's commit, so units of work that publish to one receiver commit
side by side, and the database can group their waits for the disk. In the code: `Outbox.UnitOfWorkBatch`, which writes the
rows, `Outbox.Numbering`, which runs the rounds, and `ITessageStorage.NumberCommittedTessagesAsync`. Built 2026-12-15.

- **The guarantee:** exactly-once, by a number that, once delivered, names one tessage for good. In order: a unit of
  work's tessages come after those of every unit of work that committed before it wrote its own, so after everything it
  could have seen. Every receiver gets the tessages it shares with another in the same relative order. A row that commits
  late is never skipped: it has no number until the outbox gives it one, after everything numbered before.
- **What it doesn't promise:** delivery in exactly the order the sender's database committed. Two units of work whose
  commits overlap, so that neither could see the other's work, may be delivered in either order.

## How it numbers

### A unit of work writes its rows without a number

- It inserts the tessage's row and one dispatching row for each receiver, with the dispatching rows' sequence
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
   tessage's rows in the order of their receivers: up to 500 rows, but always all the rows of a tessage or none of them. When
   rows remain, another round follows at once;
4. gives each row the next number of its receiver's stream, counting on from that pair's counter row, which only rounds
   lock now, and advances the counters;
5. commits.

It then passes each live stream the rows it numbered for that stream's receiver. A stream delivers what is numbered:
lowest number first, one exchange at a time, alone or in batches, each delivery declaring the predecessor read from
the durable rows. A round runs

- **when a unit of work that wrote rows commits,** woken by its commit hook;
- **when a stream starts,** for what the endpoint's earlier processes left unnumbered. The stream registers for the rows
  rounds number from then on before it loads its backlog, the numbered rows not yet received, so it misses none: what was
  numbered before is in the backlog, and a row in both is queued once, by its number.

A commit hook sets a flag that the next round clears *before* it reads the bound, so a row whose hook arrives after a
round began gets another round. There is no timer and no polling: every committed row is numbered at the latest by the
round its own commit hook causes, or at the next start.

**Why the outbox numbers, not each stream:** a stream that numbered its own rows when it got to them could number one of
two units of work that commit side by side before the other had committed, while another receiver's stream, numbering
later, found both committed and numbered them the other way. The two receivers would then get the two units of work in
opposite orders, which the order per pair forbids. One sequence of rounds for the whole outbox gives every receiver the
same relative order.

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
   that numbered it. One round numbers all the rows of a tessage. So two tessages that one round numbered are in write order in
   every stream; of two that different rounds numbered, the earlier round's comes first in every stream. Until 2026-12-24 a
   round's limit of 500 rows could fall between a tessage's rows. The next round then first numbered any tessage written
   earlier that had committed meanwhile, and the two receivers got the two tessages in opposite orders.

The proof of 2. Write orders are allocated in increasing order as rows are inserted (below, per engine), and A's rows
were inserted before A committed, so before B's: A's write orders are lower than B's. Say a round gives B's rows their
numbers. They were among the rows of its step 3, so their write order is at most its bound. The bound is the write order
of a row that step 2 saw, so that row was inserted before step 2 ended; and its write order is at least B's, so it was
allocated no earlier than B's, which was after A committed. So A committed before step 2 ended, before step 3 began, and
step 3 sees every row committed before it began, on every engine at read committed. So A's rows were numbered by an
earlier round, or are among step 3's rows, below B's in write order, and numbered ahead of them. ∎

**The promise, worded precisely:** a receiver gets each tessage after every tessage its sender committed before the
tessage's unit of work wrote it, and after those its unit of work published or sent before it. Not "in commit order".

**What a receiver can rely on:** a tessage never arrives before anything its sender saw before sending it, and a sender
that awaits one unit of work before it starts the next gets them delivered in that order. Only the order of units of work
that ran side by side is the outbox's choice, and their commits may be in the other order. That shows only to a third
party that read the sender's database between the two commits. One such third party is the sender's own: its local
observers (`ObserveTevents`) get tevents in the order units of work took their places in the observation queues as they
prepared. Two such units of work can't depend on each other, and a taggregate store's concurrency check makes two that
write the same taggregate one after the other. Magnus judged it the same guarantee in substance, on topic
`cd8b924d57224c3692e905235eb0d17a`.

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
  delivered at two numbers. A prototype's smoke run caught exactly that on PostgreSQL, where its unit of work
  tried to take the lock (`SKIP LOCKED`) inside the statement that numbered, whose snapshot was taken as it started: a holder that
  committed in between left it the lock and numbers it didn't see. The receiver's unique index on tessage ids rejected the
  second copy, which stopped the receiver, loudly. The lock attempt is now a statement of its own. MySQL and SQL Server take the lock
  in a statement of its own, and read committed afresh in each statement after it.
- **Stranding:** a row whose type the receiver's advertisement renounced is stranded whether it has a number or not.
  A round skips stranded rows, so a row stranded before its round never gets a number, and leaves no hole. One stranded
  after its round is a hole that the declared predecessor crosses. A round and a stranding of the same row lock
  it one after the other, and either order ends as one of those two. The reconciliation that strands reads the
  receiver's undelivered rows, numbered or not.
- **The outbox's cleanup and stranded rows:** the cleanup deletes what was received, but for the last one before the first row
  still to be delivered, which that row declares as its predecessor. A stranded row is not still to be delivered, and never a
  declared predecessor while it is unreceived, so the cleanup goes on past it. It never deletes a stranded row. So when the
  receiver had in fact admitted one, and says so as it rejects the next delivery, the row is there to be recorded as received.
  Until 2026-12-24 the cleanup stopped at the first stranded row, and never deleted anything delivered after it.
- **The rejection that carries the receiver's mark** (0.54.0-alpha): a number the receiver admitted is durable, so the
  sender's records and the receiver's still disagree only by what the sender didn't record as received, or by rows
  that someone has deleted from the outbox since.
- **Deleted rows:** a deleted row leaves a hole, as a stranded one does, which the declared predecessor crosses. Its number is
  never given to another tessage, since the counter row still counts it. If the receiver had admitted it and the
  acknowledgement was lost, the receiver's mark is above that predecessor, and the sender goes on from the mark: see
  "The receiver's inbox admits only in stream order" in [the tevent delivery model](tevent-delivery-model.md#ordering).

### The windows

- **A crash after a unit of work commits, before its rows are numbered:** they are committed and unnumbered, and the
  round that the first stream's start causes, at the endpoint's next start, numbers them.
- **A crash during a round:** it rolls back whole. Nothing it numbered was passed to a stream.
- **A crash after a round commits, before delivery:** the rows are numbered and not received, and the backlog loaded
  at the next start delivers them in number order.
- **A crash after the receiver admits, before the sender marks them received:** the backlog delivers them again, and the
  receiver acknowledges them as duplicates.
- **A lost acknowledgement:** the next delivery carries the tessages again, and the receiver acknowledges those it admitted as duplicates.
- **An endpoint replaced mid-stream, by a handover to another process:** the old process ends its units of work and its
  streams before it releases the endpoint's process lock. The new process's first stream to start has a round number
  whatever the old one left unnumbered.
- **A connection replaced while its old stream still sends:** the new stream registers for the rounds' rows, and loads
  the backlog, numbered and not received, which holds whatever the old stream didn't deliver. The receiver decides each
  delivery of the two by its rule.
- **A tommand bound to its receiver:** its dispatching row names that receiver, and its number is in that receiver's
  stream alone, which delivers it whenever that receiver next connects. A successor never gets it.
- **The stream to itself,** deferred tommands and `PublishAt`, doesn't use the outbox: it lines up on its admission row's
  lock in the endpoint's own inbox, and still has the limit the outbox lifted, as a `todo:` at
  `Coordinator.SelfSendAdmission` says.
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
- **A read sees all of a tessage's rows or none,** which the receivers' shared order rests on. From a snapshot it does. SQL
  Server's scan of the unnumbered rows alone doesn't: it can pass the place of one of a tessage's rows, come upon another,
  wait for its commit, and return it without the first. That happened every time when the tessage had been written and rolled
  back before, and never otherwise (2026-12-24). So there, one statement scans for the tessages, and then seeks all the rows of
  each tessage that the scan found. A tessage of which the scan returned a row has committed, and the seek comes after that. It
  costs no more than the scan alone. `InternalSpecifications.When_a_numbering_round_reads_the_rows_of_a_tessage_as_they_commit`
  specifies it.
- **The unique index on a pair's numbers** stays. MySQL and PostgreSQL let it hold many nulls. SQL Server lets a unique
  constraint hold one null, so there it becomes a unique index filtered to rows that have a number.

### What a gap looks like

- **A row written and not yet committed** is invisible to the round. If its write order is below the bound, the rows
  numbered past it overlapped it, and it gets the next numbers once it commits.
- **A row rolled back** leaves no row at all: a gap in the write orders, never in the numbers.
- **The numbers have no gaps,** except where a row was stranded, or deleted by someone, after it was numbered. The declared
  predecessor crosses both.

### What it costs per tessage

- **The unit of work:** no counter's upsert, and on MySQL no read of the counter after it: one or two statements fewer for
  each receiver, and no lock to wait for.
- **The outbox, for each round:** the numbering row's lock, the two reads, the lock and update of each receiver's counter,
  an update of each row it numbers, and one commit. The reads find the unnumbered rows by an index of their own, and join
  each to its tessage's row for its write order: work in proportion to the rows numbered. Under load a round numbers what
  committed during the one before, so its commit is shared by many tessages, and it runs beside the streams' deliveries.
- **A tessage that finds everything idle:** one more commit on the sender before it is posted. On MySQL with commits that
  wait for the disk, that is one more wait for the disk in its latency.
