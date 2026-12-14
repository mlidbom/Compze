# Delivering a pair's waiting exactly-once tessages in batches: design study

## Status

A design study, begun 2026-12-14 by the haigent in-order-per-key-design-study, on Magnus's go on topic
`04775377e88f47859ef8f19263734936` ("What limits a sender and receiver pair: its delivery stream delivers one tessage at
a time"). Nothing of it is built on main, and nothing is built beyond a prototype without Magnus's go on the design.

- **Where it came from:** the study of [handling in order per key](handling-in-order-per-key.md) found that once
  handling is not one at a time, a sender and receiver pair is limited by its delivery stream, which delivers one
  tessage at a time.
- **The prototype,** enough to measure and to run the delivery specifications on, is on the branch
  `delivering-in-batches-prototype`.

## The headline

A pair's delivery stream sends, in one exchange, every tessage waiting for it, up to a cap. The receiver admits them in
one transaction, and the sender marks them received in one.

- **Measured on the prototype:** a pair handles 1.2 to 2.7 times as many tevents a second, mostly 1.5 to 2, and then as
  many as its sender publishes. A backlog, such as what waits for a receiver that comes back, is handled 2 to 7 times as
  fast. A tessage alone takes as long as before. The whole suite passes on it in CI.
- **No timer and no batch size to fill.** A batch goes out as soon as the previous exchange is answered, and holds what
  arrived meanwhile. A tessage that finds the stream free goes alone, at once, as today.
- **The guarantee holds by the constructions it holds by today.** A batch is a run of consecutive sequence numbers. The
  receiver admits each of its tessages by today's rule, in the sender's turn, in one transaction. By construction, a
  batch is admitted whole, apart from tessages it already had, or refused whole.
- **No public API.** The wire carries a new request kind, so the transport's protocol version goes up.

## What limits a pair today

For each tessage, one after another (`TessagingConnection.ExactlyOnceDeliveryStream`):

1. the sender reads the tessage's predecessor from its dispatching rows;
2. it posts the tessage and waits for the answer;
3. the receiver admits it in a transaction of its own: it advances the pair's high-water mark and inserts the tessage's
   row;
4. the sender marks it received, in another transaction.

The next tessage starts only then. With a wait for the disk at each commit, that is two waits for each tessage, one after
the other. Measured on this machine (`ExactlyOnceThroughputPerformanceTests`' remarks): about 80 tessages a second on
MySQL, which waits for the disk twice at each commit, and 550 to 650 on PostgreSQL and SQL Server, whose commits here
don't wait for the drive. Ten units of work publishing at once get no more through than one.

## The design

### When a batch goes out, and what it holds

- **The stream takes the run at the head of its queue:** the lowest-sequenced waiting tessage, and each queued tessage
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
  lies between them, and that is what the read would answer.

### The exchange

- **One request carries the batch,** with each tessage's kind, id, type, body and position, as a single delivery's
  request carries them today. A batch of one is today's delivery.
- **A new request kind,** so the transport's protocol version goes from 4 to 5, and peers of the two versions refuse
  each other, as the protocol has them do.

### The receiver admits the batch as one

In the sender's turn, as today's single tessage:

1. It asserts it maps every tessage's type: as today, a type it doesn't map is a fatal failure.
2. In one transaction, it applies today's rule to each tessage in order: advance the high-water mark if it equals the
   declared predecessor and insert the row; at or below the mark, a duplicate; otherwise refused.
3. It commits, and takes each new tessage into its observers' queues and the handling order, in order, still in the
   sender's turn.

**By construction, a batch is admitted whole, apart from a run of duplicates at its start, or refused whole.** Let the
mark be M when the batch arrives, with head h declaring p:

- **M = p:** h is admitted and the mark is h. Each next tessage declares the mark, so each is admitted.
- **M ≥ h:** h is a duplicate. So is each next tessage up to M, and the one after M declares M, so from there each is
  admitted.
- **M < h and M ≠ p:** h is refused. Each next tessage is above M and declares a tessage above M, so each is refused.

The receiver asserts this shape: an admitted tessage followed by a refused one or a duplicate is a fatal failure, as any
failure to register is. A refused batch is answered as today's refusal: refused before execution, awaiting its
predecessor.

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
  A batch may repeat some of a previous one, after an answer was lost: those are the duplicates at its start.
- **A failed exchange.** Nothing of the batch was admitted, or all of it was, in one commit. The sender delivers it again:
  as a duplicate, or as new.
- **The receiver crashes before it commits.** The transaction rolls back whole. The sender delivers the batch again.
- **The receiver crashes after it commits, before the tessages take their place.** The recovery scan at its next start
  takes them into the handling order, in admission order, as today.
- **The sender crashes after the receiver commits, before it marks them received.** Its next start reloads them, and the
  receiver answers them as duplicates. The mark is one transaction, so it is never partly written; and if it were, the
  rest would be duplicates too.
- **Two streams of a pair at once,** when a connection is replaced while the old stream still sends. The receiver
  serializes them in the sender's turn, and the rule decides each tessage: of two overlapping batches, the second is
  duplicates up to the first's last tessage, and then new.
- **Stranding.** A stranded tessage never enters a queue, so it ends a run as a gap. The head after it declares the
  predecessor the durable rows name, as today.
- **A commit hook that runs late.** The tessage after it is the head of a run, declares the late one as its predecessor,
  and is refused until the late one arrives: today's behavior, and today's cost.
- **Handling, retries and marking failed** come after admission, and are unchanged.
- **Replacement topologies.** A batch is one connection's, so one receiver's. A tommand bound to its receiver waits for
  that receiver, as today.
- **The receiver stops.** A batch admitted for execution is registered whole before the drain ends. One that arrives
  later is answered as stopping, and delivered again later.
- **A stream stuck after a redeploy** (topic `78de52a667cd4943b5f15a40e389341b`): a receiver that admitted what the
  sender never recorded as received, and then dropped its type, refuses everything after it. With batches, what the
  sender may fail to record is a whole batch, not one tessage. The fix decided there, in which the receiver's refusal
  says what it last admitted and the sender records it as received, must then record that whole batch.
- **One difference from today:** a tessage the receiver can't take, of a type it doesn't map or whose body it can't read
  for its observers, also holds back the tessages ahead of it in its batch. Today those would be admitted. The failure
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
| One unit of work at a time, handled `AsAdmitted` | 81 → 144 (145) | 202 → 421 (423) | 412–443 → 649–668 (651) | 218–416 → 749–762 (751) | 207 → 554 (557) | 258 → 515 (528) |
| Ten at once, `AsAdmitted` | 91 → 149 (151) | | 431–468 → 561–576 (578) | | 315 → 377 (382) | |
| Ten at once, `HandlingOrder.None` | 94 → 159–162 (160–163) | 207 → 427 (429) | 318–368 → 445–692 (446–617) | 506–507 → 263–733 | 161 → 354–392 (355–393) | 358 → 536 (538) |

**The rounds of ten at once ran one unit of work after another.** Since 0.53.0-alpha, an exactly-once publish in a unit of
work of its own does its database work synchronously as it commits, and its `PublishAsync` returns a completed task. So
the ten loops the harness started and awaited together ran one after the other: mysql-commit-cost found it, 2026-12-14.
Those rows measure one unit of work at a time, as the first row does, and their gains stand as such. What publishers that
really run at once would get is not measured here.

### A backlog

One unit of work publishes a backlog of tevents, which wait for the delivery stream all at once, as they wait when a
receiver comes back after being down. The Receiver's handlers give up their place in the handling order, so that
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
  smallest on PostgreSQL. One batched round, PostgreSQL's Delayed with `HandlingOrder.None`, measured 263 in its second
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
counter row as it prepares to commit, and holds the lock through its commit (`Outbox.SavesOfAUnitOfWork`), disk wait
included. The lock is what makes the stream's order the order its units of work committed in. So the units of work that
publish to one receiver commit one at a time, and a database can't group their commits into one wait for the disk. How
much that limits is for a measurement with publishers that really run at once, once 0.53's lost asynchrony is fixed.

Lifting that limit means taking the sequence number some other way: a counter for each key, as part 2 of
[handling in order per key](handling-in-order-per-key.md) would have it, or a sequence assigned after the commit. Neither
is designed. Both touch what the guarantee rests on, so each would be a study of its own.

## Building it, if Magnus says go

One release of Compze.Tessaging, a minor version since peers of different versions refuse each other, in increments that
each build and pass the suite:

1. **The wire:** one request kind carries one or more exactly-once tessages, and replaces the two single kinds. The
   protocol's version goes to 5. A batch of one is all the sender sends yet.
2. **The receiver** registers what a request carries as one, as the prototype does, with one path for one tessage or
   many.
3. **The sender** takes the run at the head of its queue, up to 100 tessages or a megabyte of bodies, and marks it
   received in one transaction.
4. **Specifications:** an interrupted batch at each of today's boundaries, a batch that repeats part of an earlier one, a
   refused batch, a gap that ends a batch, and the cap. A performance fact that a pair handles what its sender publishes.
5. **Documents:** the ordering section of `tevent-delivery-model.md`, which says pipelining was left out, and the
   changelog.

**What the prototype needs on today's main,** found by taking-the-sequence-from-committed-rows, which built on it merged
with main ee35675c6 (2026-12-14):

- **The batch's refusal names the receiver's last admitted tessage.** Since 0.54.0,
  `TessageRefusedAwaitingItsPredecessorException` takes the last admitted sequence number, so the batch registration in
  `Inbox.RegistrationOfArrivingTessages` doesn't compile. Its fix: commit d8a5e2679, branch
  taking-the-sequence-baseline-batching.
- **The specifications' `FramedDeliveryRelay` must read a batch.** It reads a single exactly-once delivery from the
  request's frame, so with batches 0.54.0's specifications
  `When_a_receiver_that_admitted_a_tevent_whose_answer_was_lost_returns_no_longer_subscribing_to_it` and
  `When_a_baseline_read_overlaps_exactly_once_delivery` fail on every combination (CI run 49291320552). Its fix, reading
  each tessage of a batch: commit 2fdad594a, branch taking-the-sequence-prototype,
  `test/Compze.Tessaging.Specifications/BestEffort/FramedDeliveryRelay.cs`.

## The public API

None. The cap is internal.

## Decisions for Magnus

1. **Build delivery in batches, as above?** Recommended: yes. On its topic.
