# Delivering a pair's queued exactly-once tessages in batches: design study

## Status

A design study, begun 2026-12-14 by the haigent in-order-per-key-design-study, on Magnus's go on topic
`04775377e88f47859ef8f19263734936` ("What limits a sender and receiver pair: its delivery stream delivers one tessage at
a time"). Magnus said go on building it on topic `872c58eabf324e46ab959e76e564a287`, 2026-12-14, and it is built on the
branch `delivering-a-pairs-waiting-tessages-in-batches`, for one Tessaging release: see "How it is built", below.

- **Where it came from:** the study of [handling in order per key](../DONE/handling-in-order-per-key.md) found that once
  handling is not one at a time, a sender and receiver pair is limited by its delivery stream, which delivers one
  tessage at a time.
- **The prototype,** enough to measure and to run the delivery specifications on, is on the branch
  `delivering-in-batches-prototype`.

## The headline

A pair's delivery stream sends, in one exchange, every queued tessage, up to a cap. The receiver admits them in
one transaction, and the sender marks them received in one.

- **Measured on the prototype:** a pair handles 1.2 to 2.7 times as many tevents a second, mostly 1.5 to 2, and then as
  many as its sender publishes. A backlog, such as what waits for a receiver that comes back, is handled 2 to 7 times as
  fast. A tessage alone takes as long as before. The whole suite passes on it in CI.
- **No timer and no batch size to fill.** A batch goes out as soon as the response to the previous exchange arrives, and holds what
  arrived meanwhile. A tessage that finds the stream free goes alone, at once, as today.
- **The guarantee holds by the constructions it holds by today.** A batch is a run of consecutive sequence numbers. The
  receiver admits each of its tessages by today's rule, in the sender's turn, in one transaction. By construction, a
  batch is admitted whole, apart from tessages it already had, or rejected whole.
- **No public API.** One request kind carries a batch and replaces the two that carried one tessage each, so the
  transport's protocol version goes from 5 to 6.

## What limits a pair today

For each tessage, one after another (`TessagingConnection.ExactlyOnceDeliveryStream`):

1. the sender reads the tessage's predecessor from its dispatching rows;
2. it posts the tessage and waits for the reply;
3. the receiver admits it in a transaction of its own: it advances the pair's high-water mark and inserts the tessage's
   row;
4. the sender marks it received, in another transaction.

The next tessage starts only then. With a wait for the disk at each commit, that is two waits for each tessage, one after
the other. Measured on this machine (`ExactlyOnceThroughputPerformanceTests`' remarks): about 80 tessages a second on
MySQL, which waits for the disk twice at each commit, and 550 to 650 on PostgreSQL and SQL Server, whose commits here
don't wait for the drive. Ten units of work publishing at once get no more through than one.

## The design

### When a batch goes out, and what it holds

- **The stream takes the run at the head of its queue:** the lowest-sequenced queued tessage, and each queued tessage
  whose sequence number follows the previous one's, up to a cap.
- **The cap:** 100 tessages, or a megabyte of their bodies, whichever comes first; always at least the head. The
  prototype's numbers, to be settled by measuring.
- **A gap ends the run.** A gap is a tessage not yet queued, as when a unit of work committed before another but runs
  its commit hooks after it, or one stranded by the receiver's shrunk advertisement. The tessages after the gap go in a
  later batch, as they would go in a later delivery today.
- **There is no timer.** A batch is what arrived while the previous exchange was in flight: one tessage when they are
  few, more by themselves under load.

### What each tessage declares

- **The head declares the predecessor read from the durable dispatching rows,** as each tessage does today, so a hole
  stranding punched is crossed as today.
- **Each tessage after it declares the one before it in the batch.** Their sequence numbers are consecutive, so no row
  lies between them, and that is what the read would return.

### The exchange

- **One request carries the batch,** with each tessage's kind, id, type, body and position, as a single delivery's
  request carries them today. A batch of one is today's delivery.
- **One request kind carries one or more exactly-once tessages,** and replaces the two that carried an exactly-once
  tevent or tommand alone. So the transport's protocol version goes from 5 to 6, and peers of the two versions reject
  each other, as the protocol has them do. The sender's endpoint id goes once, since a batch is one stream's.

### The receiver admits the batch as one

In the sender's turn, as today's single tessage:

1. It asserts it maps every tessage's type: as today, a type it doesn't map is a fatal failure.
2. In one transaction, it applies today's rule to each tessage in order: advance the high-water mark if it equals the
   declared predecessor and insert the row; at or below the mark, a duplicate; otherwise rejected.
3. It commits, and takes each new tessage into its observers' queues and the handling order, in order, still in the
   sender's turn.

**By construction, a batch is admitted whole, apart from a run of duplicates at its start, or rejected whole.** Let the
mark be M when the batch arrives, with head h declaring p:

- **M = p:** h is admitted and the mark is h. Each next tessage declares the mark, so each is admitted.
- **M ≥ h:** h is a duplicate. So is each next tessage up to M, and the one after M declares M, so from there each is
  admitted.
- **M < h and M ≠ p:** h is rejected. Each next tessage is above M and declares a tessage above M, so each is rejected.

The receiver asserts this shape: an admitted tessage followed by a rejected one or a duplicate is a fatal failure, as any
failure to register is. The receiver reports the same rejection for a batch as for a single tessage. It rejects the batch before
execution, pending its predecessor.

### The sender

- **On success,** it marks every tessage of the batch received, in one transaction, and takes them out of its queue.
- **On failure,** it records the failure on the head's row, and backs off as today. The next attempt takes the run at
  the head afresh.

## The guarantee, walked through

Exactly-once in order for each sender and receiver pair, by construction.

- **In order.** The receiver admits a batch's tessages in stream order, each by today's rule, and takes them into the
  handling order in the order it admitted them, in the sender's turn. The recovery scan orders by the rows' generated
  ids, which the batch's inserts take in stream order.
- **Exactly once.** Each tessage is admitted by today's rule: once, and a redelivery at or below the mark is a duplicate.
  A batch may repeat some of a previous one, after an acknowledgement was lost: those are the duplicates at its start.
- **A failed exchange.** Nothing of the batch was admitted, or all of it was, in one commit. The sender delivers it again:
  as a duplicate, or as new.
- **The receiver crashes before it commits.** The transaction rolls back whole. The sender delivers the batch again.
- **The receiver crashes after it commits, before the tessages take their place.** The recovery scan at its next start
  takes them into the handling order, in admission order, as today.
- **The sender crashes after the receiver commits, before it marks them received.** Its next start reloads them, and the
  receiver acknowledges them as duplicates. The mark is one transaction, so it is never partly written; and if it were, the
  rest would be duplicates too.
- **Two streams of a pair at once,** when a connection is replaced while the old stream still sends. The receiver
  serializes them in the sender's turn, and the rule decides each tessage: of two overlapping batches, the second is
  duplicates up to the first's last tessage, and then new.
- **Stranding.** A stranded tessage never enters a queue, so it ends a run as a gap. The head after it declares the
  predecessor the durable rows name, as today.
- **A commit hook that runs late.** The tessage after it is the head of a run, declares the late one as its predecessor,
  and is rejected until the late one arrives: today's behavior, and today's cost.
- **Handling, retries and marking failed** come after admission, and are unchanged.
- **Replacement topologies.** A batch is one connection's, so one receiver's. A tommand bound to its receiver waits for
  that receiver, as today.
- **The receiver stops.** A batch admitted for execution is registered whole before the drain ends. One that arrives
  later receives a stopping response and is redelivered later.
- **A stream stuck after a redeploy** (topic `78de52a667cd4943b5f15a40e389341b`): walked through below, under "Through
  the mark a rejection carries".
- **One difference from today:** a tessage the receiver can't accept, of a type it doesn't map or whose body it can't read
  for its observers, also blocks the tessages ahead of it in its batch. Today those would be admitted. The failure
  is fatal either way, and stops the receiver until it is upgraded, so they wait for that too.

## What it costs: latency

- **A tessage that finds the stream free:** nothing. It goes alone, at once.
- **Under load:** less than today. Today a tessage waits for each tessage ahead of it to finish its own exchange. In a
  batch, it waits at most for the exchange in flight.
- **A large batch's exchange takes longer than a single tessage's.** The cap bounds that.

## What it gains, measured

### How

- **The prototype,** on the branch `delivering-in-batches-prototype`, measured by `DeliveryInBatchesThroughputMeasurements`
  there. A Sender and a Receiver, each with its own database, in one host. The Sender publishes exactly-once tevents,
  each in a unit of work of its own, and the Receiver's handler does nothing.
- **One build, the cap set for each round.** A cap of 1 is today's delivery, one tessage at a time. A cap of 100 delivers
  in batches. Caps of 10 and 1000, tried in one round, measured as 100 did, since batches stayed below 10 there.
- **The durability is set for each round.** Full means each commit waits for the disk, as production's does. Delayed
  means a commit returns before it is on disk.
- **Where and when:** the endpoints ran on Magnus's workstation, and their databases on threadripper's servers, over the
  network: the DbPool service that `Directory.Build.targets` names for test projects. How each of threadripper's servers
  waits for its drive at a durable commit is not measured. 2026-12-14 between 10:12 and 10:42, Debug build, Microsoft DI,
  named pipes.
  One run of each engine, two of PostgreSQL, and one more of each for the backlog. Each run started while the
  processors were less than 30% busy, with other aigents' work going on. Single rounds, so read differences under about
  20% as noise.

### Tevents handled a second

Each cell is one tessage at a time → in batches, and in brackets what the Sender published a second in the batched
round.

| Round | MySQL, Full | MySQL, Delayed | PostgreSQL, Full | PostgreSQL, Delayed | SQL Server, Full | SQL Server, Delayed |
|---|---|---|---|---|---|---|
| One unit of work at a time, handled `Ordered` | 81 → 144 (145) | 202 → 421 (423) | 412–443 → 649–668 (651) | 218–416 → 749–762 (751) | 207 → 554 (557) | 258 → 515 (528) |
| Ten at once, `Ordered` | 91 → 149 (151) | | 431–468 → 561–576 (578) | | 315 → 377 (382) | |
| Ten at once, `HandlingOrder.Unordered` | 94 → 159–162 (160–163) | 207 → 427 (429) | 318–368 → 445–692 (446–617) | 506–507 → 263–733 | 161 → 354–392 (355–393) | 358 → 536 (538) |

**The rounds of ten at once ran one unit of work after another.** Since 0.53.0-alpha, an exactly-once publish in a unit of
work of its own does its database work synchronously as it commits, and its `PublishAsync` returns a completed task. So
the ten loops the harness started and awaited together ran one after the other: mysql-commit-cost found it, 2026-12-14.
Those rows measure one unit of work at a time, as the first row does, and their gains stand as such. What publishers that
really run at once would get is not measured here.

### A backlog

One unit of work publishes a backlog of tevents, which wait for the delivery stream all at once, as they wait when a
receiver comes back after being down. The Receiver's handlers use unordered handling, so that
handling limits as little as it can. Tevents handled a second from the unit of work's commit until the last was
handled, one tessage at a time → in batches:

| | MySQL, Full | MySQL, Delayed | PostgreSQL, Full | PostgreSQL, Delayed | SQL Server, Full | SQL Server, Delayed |
|---|---|---|---|---|---|---|
| Tevents in the backlog | 300 | 1,000 | 1,000 | 1,000 | 1,000 | 1,000 |
| Handled a second | 98 → 708 | 183 → 738 | 394 → 770 | 463 → 864 | 274 → 633 | 326 → 653 |
| Tessages a batch | 1 → 75 | 1 → 91 | 1 → 91 | 1 → 91 | 1 → 91 | 1 → 91 |

Here batches come near the cap, and the gain is 1.9 to 7 times: 7 on MySQL with commits that wait for the disk, about
2 on PostgreSQL and SQL Server, where something else then limits: not measured, most likely the handling, 20 at once.

### The latency of a tessage alone

Each tevent published once the one before it was handled, the median of 50, in milliseconds:

| | MySQL, Full | MySQL, Delayed | PostgreSQL, Full | PostgreSQL, Delayed | SQL Server, Full | SQL Server, Delayed |
|---|---|---|---|---|---|---|
| Cap of 1 | 13.5 | 7.0 | 4.1 | 4.2 | 5.7 | 5.5 |
| Cap of 100 | 13.7 | 7.4 | 3.9 | 3.6 | 5.8 | 5.2 |

A tessage alone is a batch of one whatever the cap, so the two rows run the same code, and differ only by noise.

### What the numbers say

- **In batches, a pair handles what its Sender publishes.** In every batched round, tevents were handled within 1% of
  the rate they were published at. One at a time, handling fell behind publishing by up to two thirds.
- **The gain is 1.2 to 2.7 times the tevents handled a second, mostly 1.5 to 2:** largest on SQL Server and MySQL,
  smallest on PostgreSQL. One batched round, PostgreSQL's Delayed with `HandlingOrder.Unordered`, measured 263 in its second
  run against 733 in its first: disturbed, as far as I can tell, since nothing else measured slower in batches.
- **Batches stay small** while units of work publish one tessage each: 2 to 8 tessages on average. The stream sends what
  arrived during one exchange, and the Sender publishes no faster than that.
- **A backlog is where batches gain most:** 1.9 to 7 times, with batches near the cap.
- **A tessage alone takes as long as before.**

## The next limit: probably publishing to one receiver, one commit at a time

With batches, the pair is limited by how fast its Sender publishes. In these rounds the Sender published one unit of work
at a time, so that was one commit's time each: on MySQL with commits that wait for the disk, 145 to 171 a second. The
rounds meant to publish ten at once ran one after another too (above), so what concurrent publishers get is not measured.

By construction they would commit one at a time: each unit of work that publishes to a receiver locks that receiver's
counter row as it prepares to commit, and holds the lock through its commit (`Outbox.UnitOfWorkBatch`), disk wait
included. The lock is what makes the stream's order the order its units of work committed in. So the units of work that
publish to one receiver commit one at a time, and a database can't group their commits into one wait for the disk. How
much that limits is for a measurement with publishers that really run at once, once 0.53's lost asynchrony is fixed.

**A batch's exchange still costs statements for each tessage.** The sender marks each tessage received with an update of
its own, and the inbox admits each with statements of its own: in one transaction, but a round trip each.
taking-the-sequence-from-committed-rows measured on threadripper that on SQL Server this cost, 2 to 3 ms a tessage,
decides what a stream gets through, so large batches gain little there. One statement for a batch's marks, and one
command for its admissions, would make a batch's exchange cost little more than one tessage's. `performance:` comments
at `Outbox.TessageStorage.MarkAsReceivedAsync` and at the inbox's registration say so.

Lifting that limit means assigning the sequence number some other way: a counter for each key, as part 2 of
[handling in order per key](../DONE/handling-in-order-per-key.md) would have it, or a sequence assigned after the commit. Neither
is designed. Both touch what the guarantee rests on, so each would be a study of its own.

## Through the mark a rejection carries (0.54)

Since 0.54.0 the inbox's rejection says the sequence number it last admitted from the sender, its mark, and a sender that
finds the mark above the predecessor it declared records the stranded tessage at the mark as received
(`ExactlyOnceDeliveryStream.HasReceiverAdmittedStrandedTessage`). The batch through it:

- **The receiver reports the same rejection for a batch as for a single tessage.** By construction nothing of it was admitted, so its
  transaction wrote nothing. The inbox reads its mark in the sender's turn, so no admission from the sender has moved it
  since, and the rejection names the head and that mark.
- **A mark at or below the head's declared predecessor** is an ordinary rejection, such as a commit hook that runs late:
  the sender backs off, and its next attempt takes the run at the head afresh.
- **A mark above it** means the receiver admitted rows the sender stranded before recording them: a batch was admitted,
  its acknowledgement was lost, and the receiver came back without some of its types. The sender records the row at the mark as
  received, and its next attempt declares it, so the stream goes on, as with one tessage at a time.
- **What batches change:** one tessage at a time, the only tessage admitted and not recorded was the one at the mark.
  With batches it can be a whole batch, and only its last is recorded as received. The others stay recorded as stranded
  and never delivered, though the receiver has them: the sender can't distinguish them from stranded rows it never delivered.
  The guarantee holds, since stranded rows are never delivered again, but the sender's record of them is wrong. Only the
  receiver knows which it admitted, so a fix needs it to say which of the sender's stranded sequence numbers it holds. A
  `bug:` comment at `ExactlyOnceDeliveryStream.HasReceiverAdmittedStrandedTessage` says so, and a topic of its own asks Magnus.

## Through the writes before the commit (0.53 to 0.55.1)

A unit of work writes its outbox rows, and assigns their sequence numbers, just before it commits, under each receiver's
counter lock, which it holds through its commit. An asynchronous unit of work makes those writes asynchronously
(`AsyncWorkBeforeCommit`), as since 0.55.1 a memory image state store's rows too. The batch through it:

- **A batch holds only committed tessages.** A tessage enters the queue when its unit of work has committed, by the
  commit hook, or by the backlog's load at start, which reads committed rows. Whether the writes before the commit ran
  synchronously or not changes neither.
- **A unit of work that rolls back after its asynchronous writes** rolls back its rows and its counter's advance with
  them, and queues nothing: no row is left for a batch's head to declare, and the next commit assigns the sequence number.
- **Units of work commit in sequence order,** whatever ran their writes, since each holds the counter lock through its
  commit. Their commit hooks may still run out of order, which leaves a gap at the head of the queue: the run ends there,
  and the run after it is rejected until the late tessage is queued, as one tessage would be today.
- **The receiver's side is untouched by them:** the inbox's registration writes only inbox rows, in a transaction of its
  own, and the handlers' units of work, which may write taggregates asynchronously, come after admission, as before.

## How it is built

On the branch `delivering-a-pairs-waiting-tessages-in-batches`, from main with the prototype, in increments:

1. **The prototype's measuring scaffolding out.** The cap is an internal constant of the delivery stream.
2. **The wire and the receiver:** version 6 of the protocol, in which request kind 1 carries a run of exactly-once
   tessages and replaces the kinds 1 and 2; the inbox registers what a request carries through one path, whether one
   tessage or many ([the protocol's versions](multiplexed-named-pipe-transport.md)).
3. **Specifications,** in `Compze.Tessaging.InternalSpecifications`: `When_delivery_is_interrupted` interrupts a batch at
   each boundary, and its replay repeats part of the batch before it; `When_tessages_wait_in_a_delivery_stream`
   specifies the caps, a gap that ends a run, and a run rejected whole until the late tessage is queued. With the cap at 1,
   one tessage at a time as before, each of them fails. A performance fact in `ExactlyOnceThroughputPerformanceTests`
   times a backlog of 500 tevents from its unit of work's commit through to the handling of the last: 721 a second on
   MySQL, 893 on PostgreSQL and 514 on SQL Server, against 106, 381 and 270 one tessage at a time (medians, on Magnus's
   workstation against threadripper's servers, durable as production's, 2026-12-14).
4. **Documents:** the ordering section of [the tevent delivery model](../tevent-delivery-model.md), and the changelog.

What the prototype needed on main went in with it, found by taking-the-sequence-from-committed-rows: the batch's rejection
names the receiver's mark (commit d8a5e2679), and the specifications' relay reads a batch (commit 2fdad594a).

## The public API

None. The cap is internal.

## Decisions

1. **Build delivery in batches, as above?** Magnus: go, 2026-12-14, on topic `872c58eabf324e46ab959e76e564a287`, on
   compze-owner-rep's yes, with its conditions: walk the batch through 0.54's mark and 0.55.1's writes (above), and
   release it as one Tessaging minor, whose changelog says each consumer upgrades all its endpoints together.
