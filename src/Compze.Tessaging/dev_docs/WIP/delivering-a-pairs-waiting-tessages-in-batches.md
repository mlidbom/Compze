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
- **One difference from today:** a tessage the receiver can't take, of a type it doesn't map or whose body it can't read
  for its observers, also holds back the tessages ahead of it in its batch. Today those would be admitted. The failure
  is fatal either way, and stops the receiver until it is upgraded, so they wait for that too.

## What it costs: latency

- **A tessage that finds the stream free:** nothing. It goes alone, at once.
- **Under load:** less than today. Today a tessage waits for each tessage ahead of it to finish its own exchange. In a
  batch, it waits at most for the exchange in flight.
- **A large batch's exchange takes longer than a single tessage's.** The cap bounds that.

## What it gains, measured

To come, from the prototype, with each round's durability stated.

## The public API

None. The cap is internal.

## Decisions for Magnus

To come.
