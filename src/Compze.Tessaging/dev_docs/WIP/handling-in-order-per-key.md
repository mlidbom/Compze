# Handling exactly-once tessages in order per key: design study

## Status

A design study, begun 2026-12-14 by the haigent in-order-per-key-design-study, on Magnus's yes on topic
`9440928fd3fc4df0834eaab63c62f6ed` ("In order per taggregateID [or some other grouping id] instead of globally?").

- **Built,** on Magnus's go of 2026-12-18 on topic `88986a06c0a94320bd915bbd98e7f6d6` ("Overall status here?"),
  with him, on topic `0a9047cd0d184e0986e4ffe23bd6c921` ("Order per key: building it"), on the branch
  `in-order-per-key`. The guarantee is walked through again on that day's main, under "The guarantee, walked through".
  - **Release 1,** order per key: Compze.Tessaging 0.62.0-alpha, 2026-12-18.
  - **Release 2,** on topic `67c188e57983492dbe7e41290747e4c0`: increment 3, an at-least-once tommand keeping its place
    in its partition (topic `e3325bac7f0d4b6e98d484c30eb4542d`), and increment 4, offline partitions (topic
    `ab7345889d314b21baf8366d47d37fdb`), both built, under their sections.

- **Scope:** part 1 of the answer on that topic, handling per key at the receiver. Part 2, delivery per key, is judged
  only as far as the measurements show what limits a sender and receiver pair once part 1 is in place.
- **The prototype,** enough to measure, is on the branch `in-order-per-key-prototype`.
- **The measurements** are under "What it gains, measured", and what they say of part 2 under "Part 2".
- **The decisions are Magnus's,** each on a topic of its own, listed at the end. Decisions 1 and 2 are settled: where
  the key comes from, and that a declined tessage keeps its place among them all.
- **Offline ordering partitions,** added 2026-12-15, are the increment after order per key, built on it: under "Offline
  ordering partitions".

## The headline

An exactly-once endpoint declares one function, its **ordering partitioner**: it answers which **ordering partition** a
tessage belongs to, or declines the tessage.

- **Tessages of one ordering partition are handled one at a time, in the order the inbox admitted them.** Different
  partitions are handled at the same time, up to the inbox's 20 at once. One that keeps failing holds up its own
  partition.
- **A tessage the partitioner declines keeps today's order, whole.** It waits for every tessage admitted before it that
  keeps its place, partitioned or not, and every such tessage admitted after it waits for it. So declaring a
  partitioner gives up exactly one thing: the order between tessages of different partitions.
- **Nothing is stored, and nothing changes on the wire.** A tessage's partition is worked out in memory as the tessage
  takes its place in the inbox's line. Delivery, admission, deduplication, the handling claim and the stored rows are
  as they are. That is what lets the guarantee hold by the constructions it holds by today.
- **`HandlingOrder` stays as it is,** with its two members. A handler still chooses only whether its tessages keep
  their place. The partitioner says what the place is in: the tessage's partition, or else the endpoint's whole order.
- **The public API it adds is one method on the endpoint's builder and one value type.** The consumer's tessage types
  carry nothing.
- **What it gains, measured:** with a handler that takes 20 ms, `AsAdmitted` handles 48 tevents a second, and order per
  key over many keys about 900, on PostgreSQL and on SQL Server, and about 450 on MySQL: as many as
  `HandlingOrder.None`, with each key's order kept. With a handler that does nothing it gains nothing: the pair's
  delivery is the limit then.
- **Part 2 isn't what the numbers ask for.** After part 1 a pair is limited by its delivery stream, which delivers one
  tessage at a time, not by its sequence counter: ten units of work publish to one pair two to three times as fast as
  the stream delivers. Where the counter did limit, it limited `HandlingOrder.None` as well: a handler that published
  before it did its work held the counter until it committed, so such handlers were handled one at a time, whatever the
  order of handling. Lifted in Compze.Tessaging 0.53.0-alpha: the counter is now taken as the unit of work prepares to
  commit.

## The question

Magnus, on the topic:

> Do we have anything to support that? How hard would adding support for it be? Clients would wire in something that
> provides the order-partition-id given any tessage implementing an interface? [...] A tessage that does not have a
> registered partitioner would stay with the global ordering guarantee? Alternatively a partitioner would report whether
> it handles a tessage somehow instead of it being encoded in the type and requiring anything from the tessage itself..

His draft, "don't get hung up on it":

```csharp
interface IExactlyOnceTessageOrderingPartitioner<TOrderingPartitionedTessage> where TOrderingPartitionedTessage : IExactlyOnceTessage
{
   OrderingPartitionId GetPartition(TOrderingPartitionedTessage tessage);
}
```

The need behind it: an endpoint that handles the tessages of many independent things, such as the tevents of many
taggregates, handles them one at a time for the whole endpoint, although only the tessages of the same thing need their
order. One slow or failing tessage holds up all the others.

## What exists today

A handler's registration chooses a `HandlingOrder` (`src/Compze.Tessaging/TessageBus/HandlingOrder.cs`), which applies
where the endpoint's inbox handles the tessage:

- **`AsAdmitted`, the default:** the tessage keeps its place in the endpoint's order. Such tessages are handled one at
  a time for the whole endpoint, in the order the inbox admitted them. One that keeps failing holds up every other
  until the endpoint's `RetryPolicy` gives up and it is marked failed.
- **`None`:** the tessage gives up its place. It is handled as soon as the inbox has capacity, up to 20 at once, at the
  same time as anything else. A tevent gives up its place only when every handler it runs gives it up.

Nothing lies between. [Durable multi-step work on one endpoint](../DONE/durable-multi-step-work-on-one-endpoint.md),
where `HandlingOrder` was designed, named the gap: "By a key the tessage gives, such as the taggregate it concerns: the
most expressive, with `AsAdmitted` and `None` as its two extremes. No consumer needs it yet."

The mechanism is the inbox's line (`Inbox.HandlerExecutionEngine.Coordinator`): the tessages waiting to be handled, in
the order they were enqueued, with one decision, made under the coordinator's lock, of which waiting tessage may be
dispatched next.

- **A tessage that keeps its place** is dispatched only while no other such tessage executes.
- **A tessage executes from its dispatch until it is handled or marked failed,** its waits between tries included.
- **A tessage the endpoint sent itself** has its place in the line from its sender's transaction, and is passed over
  until that transaction commits. So are the endpoint's own tessages that keep their place behind it.

A consumer can't build order per key on this. With `HandlingOrder.None` two tessages of one key are dispatched at the
same time, and nothing a handler is given tells which the inbox admitted first.

## The model: ordering partitions

- **An ordering partition** is a set of tessages that an endpoint's inbox handles one at a time, in the order it
  admitted them.
- **Today an endpoint has one:** every tessage that keeps its place is in it. This document calls it the endpoint's
  order.
- **An ordering partitioner** is the endpoint's function from a tessage to the id of its ordering partition. It may
  decline a tessage, which then stays in the endpoint's order.
- **A tessage that gives up its place** (`HandlingOrder.None`) is in no partition, and the partitioner isn't asked
  about it.

Stated as what the inbox may do: declaring that two tessages belong to different partitions declares that their
handlings may run in either order, or at the same time, with the same result. Then handling the partitions at the same
time gives what handling the whole line in admission order would have given. A declined tessage is declared
independent of nothing.

## Where the key comes from

Three forms, each leaving the consumer's tessage types alone.

### 1. One partitioner for each tessage type (Magnus's draft)

A partitioner is registered for a tessage type, and is asked about the tessages of that type.

```csharp
partition.ForTevent((IOrderTevent tevent) => tevent.TaggregateId)
         .ForTommand((ShipOrder tommand) => tommand.OrderId);
```

- **For it:** typed, and it reads like the handler registrations beside it.
- **Against it: a tessage matches by type compatibility, so it can match several.** A tevent that is an `IOrderTevent`
  and an `ITaggregateTevent` matches a partitioner of each. Compze must then have a rule for which wins, such as the
  first registered or the most specific, which the consumer must learn, and which nothing shows where the partitioners
  are declared.
- **Against it: it is the larger API.** A registrar, its verbs for tevents and tommands, and the matching rule, to
  express what a `switch` expression in the consumer's own code expresses.
- **Against it: it decides by type alone.** A tessage type of which only some tessages concern one thing needs a second
  way to decline.

### 2. One partitioner, which may decline a tessage (Magnus's alternative)

The endpoint declares one function. It is asked about every tessage that keeps its place, and answers a partition, or
null for "not mine".

```csharp
endpoint.PartitionTheHandlingOrderBy(tessage => tessage switch
{
   IOrderTevent tevent => tevent.TaggregateId,
   ShipOrder tommand   => tommand.OrderId,
   _                   => null
});
```

- **For it: which rule wins is the consumer's code, in plain sight.** The arms of a `switch` are tried in the order
  written, and the compiler reports an arm that can never match.
- **For it: it is the smallest API that does the job.** One function. Compze builds the hard part, the dispatch, and
  the consumer does the easy part, naming the key, without Compze in the way.
- **For it: it can decline by the tessage, not only by its type.**
- **For it: form 1 can be built on it by a consumer who prefers it,** and not the other way round.
- **Against it:** a consumer with several modules in one endpoint combines their partitioners itself, such as with
  `??`. Compze could take several partitioners later, asked in the order declared, without breaking anyone.

### 3. A key selector at each handler's registration

The order is chosen where a handler is registered today, so the key could be too:
`ForTevent<IOrderTevent>(handler, HandlingOrder.Per(tevent => tevent.TaggregateId))`.

- **For it:** the choice shows where the handler is declared.
- **Against it: a tevent's handlers can disagree.** A tevent runs all its handlers in one unit of work. Two handlers
  that give different keys put the tevent in two partitions at once, so the model needs tessages that belong to several
  partitions from the start.
- **Against it: the key is a fact about the tessage, not about a handler:** which thing it concerns. Every handler of
  `IOrderTevent` would repeat it.
- **Against it: the largest API.** `HandlingOrder` can't stay an enum, or every handler verb, with its overloads, gains
  a parameter.

### Chosen: form 2

One partitioner that may decline, declared once for the endpoint. It is Magnus's alternative, and it is the form the
rules on Compze's public API ask for: the minimal surface, nothing a consumer can do as well itself. Magnus chose it on
topic `239b86b159494c34bbd2c119f2d32b62`, 2026-12-14.

### What the partitioner must be

- **A pure function of the tessage:** the same tessage always gets the same partition, while the process runs. It reads
  nothing but the tessage, and does no input or output. It is called once for each tessage that keeps its place, as the
  tessage takes its place in the line, on the thread that receives the tessage.
- **It may change between two processes of the endpoint.** Nothing stored holds a partition, so the next process works
  out every waiting tessage's partition again, with the partitioner it has.
- **It sees the tessage as the administration tevents show it:** a tommand, or a tevent without its publisher's
  wrapper. Each is an `IExactlyOnceTessage`.
- **A partitioner that throws is broken, and stops the endpoint,** on a fatal failure, as an arriving tessage of a type
  the endpoint doesn't map does. The partitioner decides the handling order of every tessage that keeps its place, so an
  endpoint whose partitioner throws can't keep its order. Magnus, 2026-12-18, on
  [Order per key: may the partitioner's catch-all stay?](cloyt:topic?id=7606e880cf1549bf93d3bd0a86b28257): "The
  partitioner is a fundamental piece of how messages are handled in general. Such a piece is not allowed to throw. If it
  does it is broken." The build first treated it as a handler that throws, each try failing with what it threw.
- **A tessage whose body can't be read isn't given to the partitioner.** It keeps its place in the endpoint's order, the
  most careful place, and its handling marks it failed at its first try, as since 0.57.1.

## How partitioned and unpartitioned tessages interleave

An endpoint keeps a read model of orders. Its partitioner puts each `IOrderTevent` in its order's partition, and
declines `PriceListReplaced`, which changes how every order is priced. Its inbox admits, in this order:

`Order 5 placed`, `Order 7 placed`, `Order 5 paid`, `PriceListReplaced`, `Order 7 paid`, `Order 9 placed`.

### A. Each stands alone

The endpoint's order is one more partition. A partitioned tessage waits only for its own partition, and an
unpartitioned one only for other unpartitioned ones.

- `PriceListReplaced` is handled at the same time as `Order 5 placed` and `Order 7 placed`, and `Order 9 placed`
  doesn't wait for it.
- **What it gives up:** the order between `PriceListReplaced` and every order's tevents, and that the handler of
  `PriceListReplaced` runs alone. Both silently, the day a partitioner is declared for some other tessage type.

### B. An unpartitioned tessage keeps its place among them all (recommended)

An unpartitioned tessage waits for every tessage ahead of it that keeps its place, and every such tessage behind it
waits for it.

- `Order 5 placed` and `Order 7 placed` are handled at the same time, and `Order 5 paid` after `Order 5 placed`.
- `PriceListReplaced` is handled once those three are, alone.
- `Order 7 paid` and `Order 9 placed` are handled after it, at the same time.

Why B:

- **It gives up the least.** Declaring a partitioner gives up the order between tessages of different partitions, and
  nothing else. A tessage nobody thought of keeps the order and the solitude it has today.
- **It can express A, and A can't express B.** Under B, tessages that should stand alone are given a partition of their
  own, such as one partition for all `PriceListReplaced`, or `HandlingOrder.None`. Under A, nothing can make a tessage
  wait for every partition.
- **It is one rule:** a tessage may be dispatched when no tessage it must stay in order with is ahead of it in the
  line, or executes. Two partitioned tessages must stay in order when their partitions are the same. An unpartitioned
  one must stay in order with every tessage that keeps its place.

What B costs:

- **An unpartitioned tessage makes the whole line wait:** for the partitioned tessages ahead of it to be handled, then
  for it. Rare ones cost little. An endpoint whose unpartitioned tessages are many is handled almost one at a time, as
  today.
- **A failing partitioned tessage holds up only its partition, until an unpartitioned tessage is admitted behind it.**
  That one waits for it, and everything behind that one waits too, until the failing tessage is handled or marked
  failed. That is today's wait, no worse. An endpoint that wants a failing tessage to hold up only its own partition
  gives every tessage a partition, or `HandlingOrder.None`.

### A tevent whose handlers disagree

They can't disagree about the partition: it comes from the endpoint's partitioner, not from a handler. They can still
disagree about keeping the place, and today's rule stands: a tevent gives up its place only when every handler it runs
gives it up.

| The handlers the tessage runs | The partitioner | The tessage is handled |
|---|---|---|
| All chose `HandlingOrder.None` | isn't asked | as soon as there is capacity, at the same time as anything |
| At least one keeps its place | names a partition | in order within that partition |
| At least one keeps its place | declines, or none is declared | in the endpoint's order, as under B |

A tommand's one handler is the first row or one of the other two. A tommand handled by a non-transactional
at-least-once handler never keeps a place, as today.

## The guarantee, walked through

Compze guarantees exactly-once, in-order delivery for each sender and receiver pair, and handling in that order for the
tessages whose handlers keep their place, until a tessage is marked failed. The bar is that it holds by construction.

**What part 1 changes is one thing: which waiting tessage the line may dispatch.** That is one decision, made under the
coordinator's lock, over the line and the set of executing tessages, which change only under the same lock.

- **Exactly once: unchanged.** Admission deduplicates by the pair's high-water mark. The claim of the tessage's row, the
  handler's work and the mark that it succeeded commit as one. The dispatch decision touches neither.
- **Delivery and admission: unchanged.** One sequence for each pair, admitted in stream order. No partition is known to
  the sender, the wire or the stored rows.
- **In order within a partition, by construction.** The line dispatches a tessage only when no tessage of its partition
  is ahead of it in the line or executes, and no unpartitioned tessage that keeps its place is ahead of it or executes.
  A partition's tessages enter the line in admission order, as every tessage does today, so they are handled in that
  order, one at a time.
- **How the line gets its order: unchanged, and with it a gap that today's code has.** Part 1 relies on the line's order
  exactly as `AsAdmitted` does today, and adds nothing that could disturb it. Walking it showed that the line's order
  holds by timing, not by construction: an arriving tessage is saved in a transaction that commits, and only then takes
  its place in the line (`Inbox.RegistrationOfArrivingTessages.RegisterAsync`). If the sender's connection breaks in
  between, the sender delivers the tessage again, is told the inbox has it, and delivers the next, which can take its
  place first. It is rare, and not reproduced. A tessage the endpoint sends itself has no such gap: it reserves its place
  inside the transaction that admits it. Put to Magnus on topic `09d3cbd7b33c43d99310123b5a80273a` ("An arriving tessage
  can be handled before its predecessor: a gap between admission and the line"), and taken by compze-owner-rep, whose
  haigent arriving-tessage-keeps-its-place fixed it in Compze.Tessaging 0.52.2-alpha: the inbox registers one tessage of
  a sender at a time, from before its save until it is in the handling order and the observers' queues, so a redelivery
  is answered only once the tessage has its place. Order per key needs that fix as much as `AsAdmitted` does, and no
  more: a tessage's partition is found within that turn.
- **Failure and retry.** A tessage executes from its dispatch until it is handled or marked failed, its waits between
  tries included. So a failing tessage holds its partition for as long as it is retried, and no other.
- **Marked failed.** Marking a tessage failed releases its place, as today: its partition goes on with the tessages
  behind it. It stays the one point where the order is given up, visibly, on the tessage's row. A retry by an
  administrator enqueues it at the end of the line, so it is handled after the tessages of its partition that were
  ahead of it then: out of order, as today.
- **A stop.** A stop cancels or drains what executes, and leaves the rest unhandled. Nothing about a partition needs
  saving.
- **A restart with partitions under way.** The recovery scan reads every unhandled row in admission order, waiting for
  any writer on those rows first, and enqueues them before the transport serves anything new. The partitioner is asked
  again about each. A try that was under way rolled back with its claim, so its row is unhandled and takes its place
  again, ahead of the tessages of its partition behind it.
- **A partitioner changed between two processes.** The waiting tessages get the partitions the new partitioner gives
  them, in admission order. No stored partition can contradict it, since none is stored.
- **Replacement topologies.**
  - **The endpoint's next process,** the same `EndpointId`: the process lock lets one process at a time dispatch, so a
    partition is never handled by two. The hand-over between processes is as today.
  - **A successor endpoint,** another `EndpointId`: a tessage is bound to its receiver when it is sent, and never moves.
    The successor has an inbox, a line and a partitioner of its own.
  - **A handler's registration changed across a restart:** as today, a waiting row is handled by the handlers the
    roster now has, and keeps or gives up its place as they now choose.
- **A tessage the endpoint sends itself.** It has its place in the line from its sender's transaction. Until that
  commits it is passed over, and so are the endpoint's own tessages behind it that must stay in order with it: those of
  its partition, and the unpartitioned ones. Today all the endpoint's own tessages that keep their place wait behind it.
- **What rests on an incidental atomicity: nothing new.** The decision and the state it reads are under the one lock
  that every change of the line takes. There is no second place where a partition's order is kept, and so none to get
  out of step.

### Again, on main of 2026-12-18

Walked again before building, on main at Compze.Tessaging 0.59.1-alpha, since what came after the study changed how
tessages arrive. Each change leaves the line's order built as it was, and so the walk above stands:

- **Delivery in batches (0.56.0) and one statement for each batch (0.59.1).** A batch is registered in its sender's turn
  (`Inbox.RegistrationOfArrivingTessages.TurnsOfTheSenders`): saved in one transaction, then each new tessage of it takes
  its place in the line, in stream order, before the sender's next request is registered. So a sender's tessages enter
  the line in admission order, as one at a time did.
- **Numbering the outbox in rounds (0.59.0)** changes the order in which a sender's concurrent units of work reach a
  receiver, not how the receiver admits them or orders its line. Order per key keeps whatever order the pair's stream
  admits.
- **The tommands an endpoint sends itself (0.53.0, 0.54.1)** take their places in the line as their unit of work
  prepares to commit, or just before an asynchronous one commits, while it holds the lock of the endpoint's stream to
  itself (`Inbox.AdmissionsOfAUnitOfWork`). So their line order is still their commit order. One thing for the build:
  the place is taken under the coordinator's lock, so the tessage's partition must be found before that lock is taken,
  as for an arriving tessage, and not by the partitioner run under it.
- **A tessage waiting to be tried again (0.52.3)** keeps its place, and with it its partition, among the executing
  tessages, and one due to be tried again goes before the line. Neither changes what may be dispatched next.
- **A tessage the endpoint can't deserialize (0.57.1).** The partitioner can't be asked about it, so it keeps its place
  in the endpoint's order, the careful place, and is marked failed at its first try, as today. Under
  `RetryPolicy.RetryForever` it is tried again, and holds the endpoint's order meanwhile, as it does today.
- **A hand-over to a successor (0.58.0)** is a replacement topology of the same endpoint: one process at a time
  dispatches, as above.

## The mechanism

In `Inbox.HandlerExecutionEngine.Coordinator`:

- **As a tessage takes its place in the line,** its handling choices are looked up in the roster, as today. If it
  keeps its place and the endpoint has a partitioner, the tessage is read and the partitioner asked.
- **The line knows what executes:** which partitions, and whether an unpartitioned tessage that keeps its place does.
  Today it knows one thing, whether a tessage that keeps its place executes.
- **The dispatch decision** is the one rule above, in place of today's.
- **Draining at a stop** asks the same question: whether any waiting tessage may be dispatched.

What the prototype does simply, and a build would do properly:

- **Finding the next tessage to dispatch.** The prototype walks the line from its head, as today's code does. A deep
  line with one busy partition is then walked past at every dispatch. A build keeps a queue for each partition, and the
  partitions whose head may be dispatched in the order of those heads.
- **Reading the tessage early.** The partitioner needs the tessage, which today is read from its body only when it is
  handled. A recovery scan of a deep backlog would then hold every tessage both as its body and read. A build reads it
  for the partitioner without keeping it.

One thing found on the way, which partitions would have made matter more, and which is fixed since:

- **A tessage waiting to be tried again held one of the 20 that the inbox handles at once.** A tessage took one of the
  20 when the inbox started handling it, and kept it until it was handled or marked failed, also while it waited between
  two tries, when none of its code runs. So twenty failing tessages whose handlers chose `HandlingOrder.None` stopped the
  endpoint from handling anything else for as long as they were retried, 5 minutes by default, and twenty failing
  tessages of different partitions would have done the same. Put to Magnus on topic
  `2d610459e2034c58a8c22291c1b58858` ("A tessage waiting to be tried again holds one of the inbox's 20 places"), and on
  his go fixed in Compze.Tessaging 0.52.3-alpha: a tessage waiting to be tried again is none of the 20, and takes its
  place among them again before its next try, ahead of the tessages in the line. A waiting tessage still holds its place
  in the order, and with partitions its partition, and nothing else.

### As built, 2026-12-18

On the branch `in-order-per-key`, in `Inbox.HandlerExecutionEngine.Coordinator.Line`:

- **A queue for each place:** the tessages that keep no place, the endpoint's order, and one for each ordering
  partition, each in the order of the tessages' places in the line. The heads of the partitions' queues are kept in that
  order too, all of them, and those of the partitions none of whose tessages executes. So the next tessage is the first
  that may be tried of those keeping no place, the head of the endpoint's order once nothing that keeps a place executes
  and no partition's tessage is ahead of it, or the first head of a partition at rest once nothing of the endpoint's
  order executes or is ahead of it: found among heads, not by walking the line.
- **The endpoint's own tessages wait apart** while their sender hasn't committed, and while an own tessage ahead of them
  that they must stay in order with waits apart; then they take their place in their queue, at the place they took in
  the line. No other stream waits for them, as before.
  - **The prototype differed here, narrowly:** its walk passed over an own tessage whose sender hadn't committed, but
    counted an own tessage held behind it as ahead of everything behind. In the window between one own unit of work's
    commit in the database and its completion event, the next own unit of work can commit and take its place, and the
    prototype then held other streams' tessages behind that one. Main's walk didn't, and the line doesn't.
- **A tessage's place is found before the coordinator's lock is taken,** for an arriving tessage, a retried one and one
  the endpoint sends itself: the partitioner reads the tessage from its body without keeping it
  (`TransportTessage.InComing.ReadApplicationTessageWithoutKeepingIt`), so a deep line holds bodies only.

Observed on the way, and not the line's: on MySQL, while a unit of work that sent the endpoint a tommand is held in its
commit, another endpoint's tommand to the endpoint can wait for it, in the database. Its first delivery waits on the gap
lock that the held unit of work holds on the endpoint's own stream's admission row, and later ones intermittently.
PostgreSQL and SQL Server don't wait. A specification of increment 1 that held such a commit was dropped for it. In
production the wait is one commit's.

## What it asks of the consumer

- **To name the partition well:** the widest thing whose tessages must stay in order for any handler of the endpoint.
  If one handler needs a customer's tessages in order and another only an order's, the partition is the customer.
- **Handlers of different partitions run at the same time.** What they share in memory needs locking, as with
  `HandlingOrder.None`. In the database they can wait for each other's locks or deadlock, as when two partitions update
  one summary row. A deadlock's victim fails its try and is tried again.
- **Every handler of a partitioned endpoint is in this,** not only the new ones: declaring a partitioner changes how
  the existing handlers of the tessages it names are run.
- **Nothing about where a handler publishes,** since Compze.Tessaging 0.53.0-alpha. Before it, a unit of work held its
  place in the delivery stream to each receiver from its publish to its commit, so a handler that published and then
  worked was handled no faster in order per key than with `AsAdmitted`: see the measurements, and part 2.

## What it gains, measured

### How

- **The prototype,** on the branch `in-order-per-key-prototype`, measured by `OrderOfHandlingThroughputMeasurements`, a
  test class beside the exactly-once throughput performance test
  (`test/Compze.Tests.Performance.Internals/Tessaging/ExactlyOnce/`). That test's own handler does nothing, and the
  order of handling can only matter when handlers take time, so these rounds vary the handler's time.
- **A round:** a Sender publishes exactly-once tevents to a Receiver, each in a unit of work of its own, ten units of
  work at once, each key's tevents from one of them. The Receiver's handler waits a set time, as a handler that waits
  for something outside its process does, and nothing else. A round is sized to take two to three seconds, and is timed
  from the first publish to the Receiver's handling of the last tevent.
- **Where:** both endpoints in one process, over named pipes, each with a database of its own, on this machine's own
  database servers, through the local DbPool service, 2026-12-14.
- **No engine waited for the disk at a commit:** PostgreSQL ran without synchronous commit, SQL Server with delayed
  durability, and MySQL with `innodb_flush_log_at_trx_commit` 2 since 06:04 that morning. With the wait, the haigent
  exactly-once-throughput-test measured a pair with a handler that does nothing at 75 to 85 a second on MySQL, and
  PostgreSQL and SQL Server 15 to 25% slower than without.
- **How sure:** two rounds for each figure on PostgreSQL and SQL Server, and a range below is those two. MySQL has one
  round for each. Two rounds of the same kind mostly differ by up to about 15%, and now and then by a third: the machine
  did other work meanwhile.
- **Every round held the order:** the handler counted the tevents that reached it before the tevent of the same key
  published before them, and the tevents handled at the same time as one the partitioner declined. Both counts were zero
  in every round where the order of handling promises it.

### Tevents handled a second, by the handler's time and the order of handling

| The handler waits | Order of handling | PostgreSQL | SQL Server | MySQL |
|---|---|---|---|---|
| 0 ms | `AsAdmitted` | 850 to 1,060 | 900 to 950 | 480 |
| | `None` | 810 to 910 | 820 to 950 | 490 |
| | per key, 100 keys | 910 to 1,000 | 810 to 930 | 490 |
| | `AsAdmitted`, with a partitioner that declines all | 730 to 810 | 900 to 1,030 | 470 |
| 5 ms | `AsAdmitted` | 190 | 165 to 190 | 180 |
| | per key, 100 keys | 710 to 830 | 1,030 to 1,040 | 520 |
| 20 ms | `AsAdmitted` | 48 | 48 to 49 | 46 |
| | `None` | 880 to 920 | 630 to 940 | 470 |
| | per key, 100 keys | 880 to 910 | 940 to 960 | 415 |
| | per key, 20 keys | 690 to 730 | 900 to 950 | 520 |
| | per key, 4 keys | 193 | 195 | 189 |
| | per key, 1 key | 48 | 48 | 45 |
| 100 ms | `None` | 176 to 195 | 196 | 195 |
| | per key, 100 keys | 171 to 197 | 197 | 191 |

In the same rounds, the ten units of work published 1,700 to 2,900 tevents a second on PostgreSQL, 2,300 to 3,900 on
SQL Server and 1,300 to 1,800 on MySQL: two to three times what was handled.

### With tevents the partitioner declines

Order per key over 100 keys, the handler waiting 20 ms, and some of the tevents declined by the partitioner, so that
each keeps its place among all the others:

| Declined | PostgreSQL | SQL Server | MySQL |
|---|---|---|---|
| none | 880 to 910 | 940 to 960 | 415 |
| 1 in 100 | 700 | 680 to 770 | 480 |
| 1 in 10 | 234 | 222 to 248 | 277 |

### With a handler that publishes

The handler waiting 20 ms, and publishing an exactly-once tevent of its own to a third endpoint:

| Order of handling | The handler publishes | PostgreSQL | SQL Server | MySQL |
|---|---|---|---|---|
| per key, 100 keys | nothing | 880 to 910 | 940 to 960 | 415 |
| | once it has waited | 720 | 850 to 860 | 450 |
| | before it waits | 49 | 48 to 49 | 48 |
| `None` | nothing | 880 to 920 | 630 to 940 | 470 |
| | once it has waited | 380 to 570 | 870 | 500 |
| | before it waits | 47 to 49 | 49 | 44 |
| `AsAdmitted` | before it waits | 47 | 47 to 48 | 38 |

### What the numbers say

- **With a handler that does nothing, the order of handling makes no difference.** All of them get what the pair
  delivers through: about 900 tevents a second on PostgreSQL and SQL Server, and about 480 on MySQL.
- **With a handler that takes time, `AsAdmitted` handles one at a time:** 190 a second at 5 ms and 48 at 20 ms, on
  every engine.
- **Order per key over many keys handles as many as `HandlingOrder.None`,** which is what the pair delivers: 4 to 5
  times `AsAdmitted` at 5 ms, and 18 to 20 times at 20 ms. On MySQL, where the pair delivers half as much, 3 times and
  9 to 11 times.
- **With few keys it handles one at a time for each key:** as `AsAdmitted` with 1 key, 4 times that with 4.
- **With slower handlers the inbox's 20 at once is the limit:** 171 to 197 a second at 100 ms, of the 200 that 20 at
  once would give.
- **Asking the partitioner costs nothing that shows:** the rounds with a partitioner that declines everything are within
  the rounds' own spread of those without one.
- **A declined tessage costs what it should:** each one waits for what is ahead of it and holds up what is behind. One
  in 100 took about a quarter off where the pair delivers 900 a second, and nothing that shows on MySQL. One in 10 left
  5 to 6 times `AsAdmitted`.
- **A handler that published before it worked gained nothing,** from order per key or from `HandlingOrder.None`: 47 to
  49 a second, as with `AsAdmitted`. One that publishes last loses a tenth on SQL Server, and on PostgreSQL a fifth to a
  half, in rounds that differed more than the others. Since Compze.Tessaging 0.53.0-alpha, a handler that publishes
  before 20 ms of work, with `HandlingOrder.None`, is handled 714 times a second on PostgreSQL and 514 on MySQL, and one
  that publishes after it, 938 and 471 (branch `measure-the-outbox-written-at-prepare`).

### Measured again on the build, 2026-12-18

The build, on the branch `in-order-per-key` at 59dd441b3, measured by the same rounds, `OrderOfHandlingThroughputMeasurements`,
over today's delivery: in batches, one statement for each batch, and the outbox numbered in rounds (Compze.Tessaging 0.56.0
to 0.59.1). On Magnus's workstation, against its own database servers through its DbPool service, as C-Test runs the
performance tests, which is without a wait for the disk at each commit. One round of each, of one to three seconds, on
machine-manager's go, 10:50 to 10:53; Microsoft DI, named pipes.

Tevents handled a second:

| The handler waits | Order of handling | PostgreSQL | SQL Server | MySQL |
|---|---|---|---|---|
| 0 ms | `AsAdmitted` | 1,473 | 1,081 | 828 |
| | `None` | 6,621 | 2,403 | 1,471 |
| | per key, 100 keys | 9,223 | 6,902 | 3,105 |
| | `AsAdmitted`, with a partitioner that declines all | 1,648 | 1,382 | 490 |
| 5 ms | `AsAdmitted` | 166 | 172 | 115 |
| | per key, 100 keys | 3,226 | 3,191 | 2,767 |
| 20 ms | `AsAdmitted` | 40 | 42 | 39 |
| | `None` | 921 | 939 | 595 |
| | per key, 100 keys | 851 | 663 | 586 |
| | per key, 20 keys | 952 | 938 | 886 |
| | per key, 4 keys | 192 | 193 | 187 |
| | per key, 1 key | 47 | 46 | 45 |
| | per key, 100 keys, 1 in 100 declined | 782 | 801 | 661 |
| | per key, 100 keys, 1 in 10 declined | 219 | 208 | 158 |
| | per key, 100 keys, publishing before it waits | 741 | 831 | 804 |
| | per key, 100 keys, publishing once it has waited | 915 | 847 | 822 |
| | `None`, publishing before it waits | 658 | 679 | 248 |
| | `AsAdmitted`, publishing before it waits | 43 | 46 | 31 |
| 100 ms | `None` | 197 | 195 | 195 |
| | per key, 100 keys | 197 | 196 | 191 |

- **Every round held the order:** no tevent reached the handler before an earlier one of its key, and none ran beside
  one the partitioner declined, where the order of handling promises it.
- **With a handler that takes time, per key handles 15 to 22 times `AsAdmitted`:** at 20 ms, 586 to 851 a second against
  39 to 42; at 5 ms, 2,767 to 3,226 against 115 to 172.
- **The inbox's 20 at once is now the limit, not the pair's delivery:** at 20 ms, per key over 20 keys and `None` come
  near the 1,000 a second that 20 at once allow, and at 100 ms all reach the 200.
- **With a handler that does nothing, per key gains too now,** 3.7 to 6.4 times `AsAdmitted`, since delivery in batches
  delivers faster than one at a time handles. These rounds lasted a quarter of a second to a second and a half, so their
  figures are the least sure.
- **A handler that publishes before it waits no longer costs order per key anything:** 741 to 831, against 47 to 49 before
  Compze.Tessaging 0.53.0-alpha.
- **How sure:** one short round each, on a machine doing other work; two rounds of the same kind differed by up to a
  third in the first measurements.

**With commits that wait for the disk, as production's,** the performance fact `ExactlyOnceThroughputPerformanceTests.
TenAtOnce_publish_exactly_once_tevents_of_100_keys_through_to_a_remote_handler_that_takes_20_ms_in_order_per_key...` measured,
5 runs on each engine, 10:57 on machine-manager's go: medians of 392 a second on MySQL, 815 on PostgreSQL and 885 on SQL
Server, the runs within 353 to 472, 778 to 845 and 860 to 906. Its limits are two thirds of those: 260, 540 and 590. The
measuring rounds above were removed from the branch once recorded.


## Part 2, delivery per key, as far as the measurements judge it

Part 2 would give each key a delivery sequence of its own, so that publishing to different keys stops lining up on the
pair's sequence counter. The measurements say where a pair is limited once part 1 is in place:

- **The pair's delivery stream is the limit, once handling keeps up:** about 900 tevents a second on PostgreSQL and SQL
  Server and about 480 on MySQL, whatever the order of handling. With a wait for the disk at each commit, 75 to 85 on
  MySQL, by exactly-once-throughput-test's rounds.
- **Its sequence counter is not:** ten units of work publish to one pair two to three times as fast as the stream
  delivers.
- **The stream delivers one tessage at a time,** and for each one the sender reads its predecessor, posts it and waits
  for the answer, the receiver admits it in a transaction of its own, and the sender marks it received in another. On a
  database that waits for the disk at each commit, that is two waits for the disk for each tessage, one after the
  other.
- **The counter limited in one case: a unit of work that published and then went on working.** The outbox took the
  counter where the unit of work published, and held it until the unit of work committed, which is what makes the
  sequence order the commit order. Handlers that published to one receiver so lined up from their publish to their
  commit: the 48 a second above, with `HandlingOrder.None` as much as with order per key.

So part 2 isn't what the numbers ask for. Two smaller changes would lift the two limits, each keeping the one stream
for each pair, and the construction the guarantee holds by:

- **Delivering the stream's waiting tessages several at a time:** one exchange, one admitting transaction and one mark
  for the lot, admitted in stream order as one. For the first limit. Not designed or measured.
- **Taking the sequence at the end of the unit of work,** as it prepares to commit: the counter is then held for the
  commit alone, and sequence order is still commit order. For the second. Built, on Magnus's go on topic
  `ed4c248cd39c495080acfe5cb2438a3c`, and released in Compze.Tessaging 0.53.0-alpha, for the outbox and for the
  endpoint's stream to itself (`Outbox.SavesOfAUnitOfWork`, `Inbox.AdmissionsOfAUnitOfWork`).

Part 2 itself stands as compze-owner-rep judged it, large, and with one thing more: the key would have to be known to
the sender, so it would be the publisher's, where part 1's is the receiver's.

## The public API it would add

All in Compze.Tessaging, which is in alpha. The snames are chosen, marked `review-naming:` in the prototype, and
Magnus's to change.

```csharp
namespace Compze.Tessaging.TessageBus;

///Names an ordering partition of an exactly-once endpoint: the tessages of one partition are handled one at a time,
///in the order the endpoint's inbox admitted them.
public readonly struct OrderingPartitionId : IEquatable<OrderingPartitionId>
{
   public static OrderingPartitionId FromGuid(Guid id);
   public static OrderingPartitionId FromEntityId(EntityId id);
   public static OrderingPartitionId Named(string name);
   public static implicit operator OrderingPartitionId(Guid id);
}
```

```csharp
public sealed class ExactlyOnceEndpointBuilder
{
   ///Declares the endpoint's ordering partitioner. Declared at most once.
   public ExactlyOnceEndpointBuilder PartitionTheHandlingOrderBy(Func<IExactlyOnceTessage, OrderingPartitionId?> orderingPartitionOf);
}
```

- **Declared on the builder,** which an endpoint's declaration reaches in its `Declare` override. An override of its own on
  the declaration, beside `RetryPolicy`, can come when someone misses it.
- **A value type of its own for the partition's id,** rather than any object with equality: an object without value
  equality would put every tessage in a partition of its own, and give up the order silently.
- **The conversion from `Guid`** lets the arms of the `switch` above return an id as it is. `FromGuid` is the same by
  sname, as .NET's design rules ask of a conversion. `Named` is for a thing with no `Guid` for an id, and for a partition
  that is no one thing's.
- **No conversion from `EntityId`,** found as the build began (2026-12-18): `EntityId` is a class, so in
  `tessage switch { IOrderTevent it => it.TaggregateId, _ => null }` the switch's type is `EntityId`, and the `null`
  that declines would convert into the partition of a missing id, and throw. `FromEntityId` stays, and an `EntityId`'s
  `Value` converts as a `Guid`.
- **`HandlingOrder`'s documentation changes,** not its members: `AsAdmitted` is in order within the tessage's ordering
  partition, which is the endpoint's whole order unless a partitioner names another.
- **Nothing is spent where no partitioner is declared:** no tessage is read early, and the dispatch decision is
  today's.

How it meets the rules on Compze's public API:

- **Only Compze can build it.** Order per key needs the inbox's line. A consumer can't get it from `HandlingOrder.None`
  and a lock of its own.
- **Designed for every consumer:** it asks for the one thing only the consumer knows, which thing a tessage concerns,
  and nothing about how the consumer's types are shaped.
- **The framework's surface stays minimal:** one function. The convenience of a partitioner for each tessage type is the
  consumer's to build.

## Building it, if Magnus says go

A release of Compze.Tessaging, through compze-owner-rep's freeze, in two increments that each build clean and pass
the suite:

1. **The inbox's line keeps a queue for each place in the order,** with no change in what it does.
2. **The ordering partitioner:** the public API above, the dispatch rule, and what the documents say of the handling
   order: `HandlingOrder`'s own documentation, [the tevent delivery model](../tevent-delivery-model.md) under
   "Ordering", and the public page on delivery guarantees.

What the specifications would hold, through the public API alone, beside
`Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order`:

- **Within a partition:** a tessage is handled once the one before it has been, while that one's handler waits, and
  while its tries fail.
- **Between partitions:** a tessage is handled while a tessage of another partition waits or fails.
- **A declined tessage:** waits for a partitioned one ahead of it, and a partitioned one behind it waits for it.
- **Marked failed:** the tessages of its partition behind it are then handled.
- **The handlers' choices:** a tessage whose handlers all chose `HandlingOrder.None` isn't asked about, and a tevent
  one of whose handlers keeps its place is partitioned.
- **A partitioner that throws:** the endpoint stops on a fatal failure, whether the tessage arrived or the endpoint sent
  it itself.
- **A tessage whose body can't be read:** marked failed at its first try, and the tessage of its partition behind it is
  handled.
- **A tessage the endpoint sends itself:** partitioned as any other, and held up by one of its partition whose sender
  hasn't committed.
- **A restart with partitions under way:** each partition's tessages are handled in the order they were admitted.

## What fits the model later

Not designed here, and nothing above stands in their way.

- **A tessage that belongs to several partitions,** such as a transfer between two accounts: it waits for both, and
  both wait for it. The rule is the same with sets of partitions.
- **A declared number of handlings at once,** in place of the fixed 20: with many partitions and slow handlers, the 20
  becomes the limit.
- **Several partitioners,** asked in the order declared, for an endpoint composed of modules.
- **The partitioner seeing a tevent's publisher,** through its wrapper.

## Offline ordering partitions

Added 2026-12-15, on Magnus's yes on topic `22e016eb8fc74777a2a08731cc9d460d` ("Hmmm. This feels sort of like something
we could implement elegant support in compze for....."), his idea: an ordering partition can be declared offline, and its
tessages then wait in the inbox, rather than being tried and failing. The increment after order per key, built on it.

### The need

An ordering partition whose tessages can't be handled for a while, for a reason the application knows and that isn't a
failure. Its tessages should wait in the inbox, untried, and be handled in order once the reason has passed, while the
other partitions go on.

The first consumer is Cloyt (topic `33bf7a3a482c4ee1a6db779950448986`, entries 12 to 23):

- **Every message to an aigent would be one exactly-once tommand to Cloyt's endpoint,** which holds the aigent as a
  taggregate, and the endpoint's partitioner would put it in the aigent's partition.
- **The aigent's harness run,** which the tommand's handler gives the message to, can be paused or gone for days while
  the endpoint runs.
- **Today Cloyt keeps waiting messages in rows of its own,** and a worker of its own delivers them when the run comes
  back.

What the inbox would do with such a tommand without offline partitions: try it, fail, and try it again on the retry
schedule until the endpoint's retry policy gives up, 5 minutes by default, and mark it failed. Under
`RetryPolicy.RetryForever` it would be tried every minute for as long as the run is paused, each try a failed try in the
log and the administration tevents.

### The model

- **An ordering partition is online or offline.** Every partition is online until the application takes it offline.
- **The inbox handles none of an offline partition's tessages.** It admits, deduplicates and stores them as any other,
  and keeps them out of its line, in admission order: no tries, no waits to be tried again, no failed tries, and none of
  the 20 it handles at once.
- **A try under way when its partition goes offline runs to its end.** If it fails, its failed try is recorded and the
  tessage is kept, at the head of its partition's tessages, untried until the partition is back online.
- **Brought back online, the partition's tessages take their places at the end of the line, in admission order,** as a
  tessage retried by an administrator does. So they're handled in their own order, after the tessages the line holds
  then.
- **The time a tessage is kept doesn't count toward its failing time,** so its retry policy measures only the time it
  was tried and waited to be tried again.
- **The offline state is the application's.** Compze stores nothing of it. A partition goes offline and comes back when
  the application says so. A new process of the endpoint starts with every partition online, and the application takes
  offline what it holds offline as the endpoint starts, before it handles anything.

### A declined tessage and an offline partition

Under decision 2, B, a declined tessage waits for every tessage ahead of it that keeps its place. Kept in the line, an
offline partition's tessages would hold up every declined tessage behind them, and through it everything behind that,
for as long as the partition is offline. For Cloyt, where some aigent is nearly always paused, that is the endpoint's
whole order, nearly always.

- **Out of the line while offline (chosen: Magnus "agreed", 2026-12-15).** A declined tessage doesn't wait for an offline partition's tessages:
  they aren't in the line. Brought back online, they take their places behind it. What it gives up: the order between an
  offline partition's tessages and the declined tessages admitted while they were kept. Within the partition, the order
  is kept.
- **In the line, and waited for.** B kept whole. The cost: one offline partition holds up every declined tessage, and so
  the endpoint's whole order, until it is back. An endpoint with offline partitions would have to decline nothing, which
  nothing checks.

Why out of the line:

- **The point of taking a partition offline is that the endpoint goes on without it.** A hold of the whole order, for
  days, by a pause the application chose, is what the feature is there to prevent, and it would show as nothing but an
  endpoint that stopped handling.
- **A tessage that leaves the line already comes back this way:** one marked failed and retried by an administrator
  takes its place at the end of the line, out of order with what was ahead of it (under "Marked failed" above).
- **The partition's own order,** the order the consumer asked for in declaring it, is kept by construction.

The strongest argument for keeping them in the line: B promises a declined tessage its order with every tessage that
keeps its place, and offline adds an exception a consumer must know. A declined `PriceListReplaced` would be handled
before the older tevents of an order whose partition is offline, which would then be priced by the new list.

### The guarantee, walked through

Everything under "The guarantee, walked through" above holds. Offline changes which tessages are in the line, under the
coordinator's lock, and nothing else.

- **Exactly once, delivery and admission: unchanged.** An offline partition's tessages are admitted and stored as any
  other. The claim, the handler's work and the mark that it succeeded commit as one when they are handled.
- **In order within a partition, by construction.** A partition's tessages are either all in the line or all kept out of
  it. Taking it offline and bringing it back move all of them, in admission order, in one turn under the coordinator's
  lock. A tessage of it admitted while it is offline is kept behind them. A try under way when it goes offline is its
  oldest, and if it fails it is kept at their head.
- **A partition goes offline during a handling.** The try runs to its end: committed, the tessage is handled; failed, its
  failed try is recorded and it is kept. The try isn't cancelled, which would make it fail for a reason not its own. So a
  handler can still run just after the application has taken its partition offline, and must cope with that: for Cloyt,
  a harness run that went away during the handoff, which it must cope with anyway.
- **A partition comes online during a handling.** Of an offline partition, at most one tessage executes: the try under
  way when it went offline. Brought back, its kept tessages take their places in the line, and the line's rule holds
  them until that try has ended, as it holds an online partition's tessages behind a try under way.
- **A tessage waiting to be tried again when its partition goes offline.** Its wait ends, its failing clock stops, and it
  is kept at the head of its partition's tessages. Brought back, it is tried when its turn comes, with no further wait.
- **A restart while a partition is offline.** Nothing of offline is stored. The recovery scan enqueues every unhandled
  row in admission order, as today. The application takes its offline partitions offline in the endpoint's `WhenClaimed`
  work, which runs before the endpoint handles anything, and their tessages leave the line then. A failed try recorded
  before the restart stays recorded, with its failing time.
  - **What a restart can change** is the order that offline gave up: after a restart with the partition back online, the
    scan enqueues its tessages and the declined tessages admitted while they were kept in admission order.
  - **An application that doesn't take a partition offline again at start** has its tessages tried. They fail, and are
    retried as any failing tessage until the retry policy gives up: visibly, in the log and the administration tevents.
- **A tessage the endpoint sends itself, in an offline partition.** It has its place from its sender's transaction, as
  today, and is kept with its partition: withdrawn if its sender rolls back, and handled once its sender has committed
  and its partition is back.
- **Marked failed, and retried by an administrator.** A retried tessage of an offline partition is kept behind its
  partition's kept tessages, where it would have taken its place at the end of the line.
- **A stop, and replacement topologies.** A stop leaves the kept tessages unhandled, as any waiting tessage. The next
  process of the endpoint, or the one it is handed over to, is told what is offline by the application's `WhenClaimed`
  work. A successor endpoint has partitions of its own.
- **Kept tessages aren't in flight.** The tessages-in-flight tracker, which a testing host waits on to find its
  endpoints at rest, is told the inbox is done with them as they leave the line, and of them again as they come back, as
  for a scheduled tevent publication waiting for its time.
- **What rests on an incidental atomicity: nothing new.** Taking offline, bringing online, the line and the kept
  tessages change only under the coordinator's lock.

### Many tessages kept, for long

Today the line holds every tessage it is to handle, with its body, and once the tessage has been read, the tessage too. A
partition offline for days with many tessages would hold them all in memory for days.

- **A build keeps a tessage out of the line without its body:** its id, its sender, its type and its place among its
  partition's tessages. Brought back online, the partition's bodies are read again from their rows, in admission order.
- **That costs a read of the partition's rows** when it comes back, which for Cloyt is an aigent's waiting messages.
- **The recovery scan reads every unhandled row with its body, as today,** and the partitioner reads each tessage. Those
  of an offline partition drop their bodies as they leave the line. A scan of a deep backlog costs what it costs today.

### What it asks of the consumer

- **To hold the offline state, and tell Compze each change,** at each start included.
- **A tessage that brings a partition back online must not be in it,** or it is never handled. For Cloyt, the tommand
  that resumes an aigent isn't partitioned by that aigent.
- **Its handlers to cope with a partition taken offline during a try.**
- **To take a partition offline only for what retrying soon won't mend:** nothing brings it back but the application.

### Cloyt's two cases

agentharness-facades named the two cases it judges the design by, on topic `22e016eb8fc74777a2a08731cc9d460d`, entry 6.
Both hold with the design as it stands.

**An aigent paused on Friday and resumed on Monday.**

- **The partition is the delivery to the aigent's harness, not everything about the aigent.** The partitioner puts the
  tommands that give an aigent a message in its delivery partition. Resume, End and the like are declined, or given
  `HandlingOrder.None`, or a partition of their own.
- **Friday's sender learns at once that Cloyt kept the message:** its send commits with its unit of work, whatever the
  partition's state. Taking a partition offline changes nothing in delivery and admission.
- **Monday's Resume runs while Friday's message is kept,** since it isn't in the delivery partition. Declined, it doesn't
  wait for the kept tessages if Magnus answers decision 5 as recommended. Otherwise it must be `HandlingOrder.None` or in
  a partition of its own, which never wait for another partition. Resume brings the delivery partition back online once
  its unit of work has committed, and Friday's message is the first handled.
- **End, with messages still kept:** the application brings the partition back online, and the handlers, finding the
  aigent ended, settle each message by what Cloyt knows of it (agentharness-facades, entry 10): one never given to the
  harness is refused; one whose receipt proves it was taken is settled without a notice; one given and whose receipt
  stays inconclusive is told to its sender as one that may not have reached the aigent. Each is then handled, so none is
  given again. Compze never settles a kept tessage any other way.

**The harness takes A, and its answer is lost.**

- **A's try fails, as a try whose outcome is unknown:** its handler's unit of work rolls back, A stays unhandled at the
  head of its partition with its failed try recorded, and B waits behind it. Other partitions go on.
- **Its next try asks the harness whether it took A** before giving it again: Cloyt's receipt check, which makes the
  handoff idempotent, as with any outside work in a transactional handler.
- **Nothing is held open between two tries:** no transaction, no handler, and, since Compze.Tessaging 0.52.3-alpha, none
  of the 20 tries the inbox runs at once. Across a restart, the recovery scan enqueues A ahead of B, as their rows were
  admitted.
- **When the receipt can't be checked until the run comes back,** Cloyt takes the partition offline, in A's try or
  elsewhere: A is kept at its partition's head, untried, with B behind it, until the partition is back.
- **What keeps A ahead of B is A staying unhandled:** if the endpoint's retry policy gives up on A, A is marked failed
  and B goes on. An endpoint for which that must never happen declares `RetryPolicy.RetryForever`, or takes the partition
  offline before the policy gives up.
- **A try holds a transaction while it runs,** the handoff included, until the handler's transaction times out. Compze's
  handlers for outside work that run after a short committed claim, the non-transactional at-least-once ones, keep no
  place in any order today, so they can't serve here. Cloyt's delivery step is such a handler today: the next section.

### An at-least-once tommand keeping its place in its partition

Not designed before agentharness-facades asked for it (entry 10): a handler whose outside work runs after a short
committed claim, holding no transaction while it runs, that keeps its place at the head of its partition. So a harness
call that stalls holds no transaction, and still holds up the tommands behind it.

**What Cloyt has meanwhile,** on its waiting-messages branch at c91d0458b1: the fact
`When_ordinary_messages_are_offered_to_an_aigent.two_offers_wait_while_paused_and_reach_the_resumed_conversation_once_in_order_after_handover`
offers two messages to a paused aigent through Cloyt's tapi, hands the endpoint over, resumes the aigent, and reads from
the Codex double's transcript that both reached it once, in order. Its builder confirms that an at-least-once tommand
keeping its place at its partition's head would replace its own choice of the next row to deliver and its deferral
timer. What stays Cloyt's: the offer's immediate outcome, the domain reason a message waits, and the harness's receipt.

**Built, as increment 3,** on topic `e3325bac7f0d4b6e98d484c30eb4542d`, for release 2. The specifications are in
`Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands`.

**What it was before.** A tommand of a non-transactional at-least-once handler (`RegisterNonTransactionalAtLeastOnceTommandHandlers`)
never kept a place in the order. Its try claims it in a unit of work that commits, runs the outside work with no
transaction held, and records the outcome in another, as its registration's `TommandExecutionPolicy` says. Between two
tries it left the line, as a scheduled tevent publication does, and took a new place when it was due. One the
partitioner declines still does.

**How the inbox does it:**

- **The room for tries is kept for each kind of try,** `Coordinator.TriesOfAKind`: the transactional tries, 20 at once,
  and each non-transactional registration's, its `MaximumConcurrentTries`. A tessage waiting to be tried again holds
  none, and once due it goes before the tessages of its kind in the line. Each executing tessage records what it does,
  so ending its execution gives back what it held, however it ends.
- **The line asks one question of every tessage,** whether it may be tried now. The heads of the partitions at rest are
  grouped by kind of try, since the answer is the same for a whole kind: the first that may be tried is found among the
  groups' firsts, however many partitions wait for room.
- **A tessage left unhandled at the stop holds its place for the rest of the process.** Found while building it: a
  non-transactional try is cancelled as the stop begins, while the inbox still handles what it can before stopping. Had
  the cancelled tommand given back its place, a step of its partition behind it would have been handled before it.
  Transactional tries were never cancelled before dispatch stopped, so nothing else changes.

**What keeping its place takes,** as Magnus decided on topic `85f24bb89994470ab93e194ac1776c7f` ("Order per key: may an
at-least-once tommand keep its place in its partition?"), 2026-12-18:

- **No change to its registration.** The partitioner is asked about it too, and if it names a partition, the tommand
  keeps its place in it. Magnus: "If the partitioner returns an id for these tommands they should just respect it?"
- **One it declines keeps no place, as today,** not the endpoint's whole order, which would hold up every endpoint's
  at-least-once work the day it declared a partitioner. So declining means the endpoint's order for a transactional
  handler's tessage, and no order for an at-least-once handler's. Magnus: "agreed".
- **The partitioner takes every tessage that keeps its place:** an `IAtLeastOnceTessage`, of which `IExactlyOnceTessage`
  and `IAtLeastOnceTommand` are both kinds. In the first release already, so that it doesn't change in the second.
- **It holds its partition's place from its dispatch until it is handled or marked failed,** its waits between tries
  included, as a transactional tessage does since Compze.Tessaging 0.52.3-alpha: it no longer leaves the line between
  tries. In the second release, with offline partitions.
- **Its tries count against its registration's `MaximumConcurrentTries`,** and its waits against nothing, as today.

**The guarantee, walked through:**

- **In order within the partition: by the same rule of the line.** What changes is which tessages keep a place, not how
  the line decides: a partition's tessage is dispatched only when none of its partition is ahead of it or executes.
- **A harness call that stalls:** its registration's `CancelTryAfter` cancels the try, its failure is recorded, and its
  retry policy decides. Meanwhile no transaction is held, and the tommands behind it in its partition wait.
- **A restart during a try:** the tommand's inbox row is unhandled, so the recovery scan enqueues it in admission order,
  ahead of the tommands behind it. The journal's claim left by the earlier process is superseded by the next try's
  claim, as today, and the next try's `ITommandAttempt.PreviousAttemptWithoutOutcome` names the interrupted one: Cloyt's
  handler checks its receipt first.
- **Its partition goes offline during a try:** the outside work runs to its end; failed, the tommand is kept at its
  partition's head, as a transactional one.
- **What it can't give:** at-least-once outside work can run more than once, as today. The receipt check is what makes
  Cloyt's handoff once.

**The public API it adds:** the partitioner's parameter widened to `IAtLeastOnceTessage`. Decision 8, settled.

### The public API it would add

As compiling code, with its full doc comments, on the branch `in-order-per-key-prototype`:
`src/Compze.Tessaging/TessageBus/IOrderingPartitions.cs` (commit 20d343255). Not implemented there. In short:

```csharp
namespace Compze.Tessaging.TessageBus;

///<summary>Takes the ordering partitions of an exactly-once endpoint offline and brings them back online. The endpoint's inbox
/// keeps an offline partition's tessages, untried, and handles them in order once the partition is back online. In each
/// process of the endpoint, every partition is online until taken offline. Resolved from the endpoint's container once the
/// endpoint declares an ordering partitioner.</summary>
public interface IOrderingPartitions
{
   ///<summary>From now on, the inbox tries none of <paramref name="partition"/>'s tessages until it is brought back online. A try
   /// under way runs to its end.</summary>
   void TakeOffline(OrderingPartitionId partition);

   ///<summary>The inbox handles <paramref name="partition"/>'s tessages again, oldest first, behind the tessages its line holds
   /// now.</summary>
   void BringOnline(OrderingPartitionId partition);
}
```

- **The application tells Compze, rather than Compze asking the application.** Compze then changes its line at the
  moment the partition goes offline or comes back, under its lock, without calling application code there. A function
  Compze asked at each dispatch would run under the inbox's lock, and could neither read a database nor take a lock of
  the application's. The application keeps no copy of its state in memory for Compze to ask.
- **It takes effect at once, also in a unit of work.** An application that changes its offline state in a unit of work
  tells Compze once it has committed, with `IUnitOfWorkResolver.OnCommittedSuccessfully`. A try dispatched between the
  commit and the call is a try under way as the partition goes offline.
- **Telling it what it already holds changes nothing:** an application can tell Compze its state, as at a start, without
  tracking what it told before.
- **Nothing else changes:** `PartitionTheHandlingOrderBy` and `OrderingPartitionId` are as above.

### Building it

Built as increment 4, on topic `ab7345889d314b21baf8366d47d37fdb`, for release 2. The specifications are in
`Given_an_endpoint_that_takes_ordering_partitions_offline`.

- **The line keeps an offline partition's tessages out of it,** `Line.KeptTessages`: the one whose try was under way as
  the partition went offline, if it wasn't handled, and behind it the rest in the order of their places. Every way a
  tessage readies in the line checks its partition, so one admitted while its partition is offline, or one the endpoint
  sent itself whose sender commits then, is kept at once. The line tells the tessages-in-flight tracker of each tessage
  it keeps and takes back.
- **An executing tessage finds out at each step of its wait,** under the coordinator's lock: as its failed try ends, as
  it starts to wait, as it becomes due, and as it would begin its next try. Taking its partition offline ends a wait
  for its time. So no step can run on a stale reading of whether the partition is offline.
- **Its failing clock stops when it is kept** (`HandlerExecutionTask.WasKept`), and starts again at its next dispatch.
- **Not built: the kept tessages without their bodies.** A kept tessage holds its body, as a waiting one does. For
  Cloyt, an aigent's waiting messages, that is little. Should an endpoint keep many tessages for long, the body can be
  dropped and read again as its partition comes back, at the cost of a read of the partition's rows.
- **An at-least-once tommand kept and brought back waits for the time its registration's retry policy set,** which its
  journal holds, rather than being tried at once as a transactional tessage is.

The specifications, through the public API alone:

- **An offline partition's tessage isn't tried,** and is handled once the partition is back online. Another partition's
  tessages are handled meanwhile.
- **A partition's tessages, those kept and those admitted while it is offline,** are handled in admission order.
- **A declined tessage behind an offline partition's tessages is handled,** and they after it, once back online.
- **A try under way as its partition goes offline:** committed, handled; failed, kept, and tried again once back, its
  failing time not counting the time kept.
- **A tessage waiting to be tried again as its partition goes offline** isn't tried until the partition is back.
- **A restart with a partition taken offline in `WhenClaimed`:** its tessages aren't tried.
- **A testing host's wait for its endpoints to be at rest** doesn't wait for kept tessages.

## Decisions for Magnus

Each on a topic of its own, linked to topic `9440928fd3fc4df0834eaab63c62f6ed`.

1. **Where the key comes from:** settled, one partitioner that may decline, form 2. Magnus, on topic
   `239b86b159494c34bbd2c119f2d32b62` ("Order per key: one partitioner that may decline, your alternative?"),
   2026-12-14: "LGTM".
2. **How partitioned and unpartitioned tessages interleave:** settled, an unpartitioned tessage keeps its place among
   them all, B. Magnus approved it on topic `5fd508ab534a43e88388f7257605075c` ("Order per key: does a tessage with no
   key wait for the keyed ones?"), 2026-12-14, and on 2026-12-16: "I do agree. Paused partitions being an exception, as
   mentioned elsewhere": decision 5.
3. **Whether to build it,** with the public API above: topic `228a46cef40249238acffe692cbc67fd` ("Order per key:
   measured, and whether to build it"). Recommended.
4. **Whether delivering a pair's waiting tessages several at a time is worth a study,** by a haigent of
   compze-owner-rep's: topic `04775377e88f47859ef8f19263734936` ("What limits a sender and receiver pair: its delivery
   stream delivers one tessage at a time"). Recommended. The other limit found under part 2 is lifted: topic
   `ed4c248cd39c495080acfe5cb2438a3c` ("A handler that publishes before it works is handled one at a time, whatever its
   handling order"), released in Compze.Tessaging 0.53.0-alpha.
5. **Offline partitions: does a declined tessage wait for an offline partition's tessages?** Settled: no, they're out
   of the line while offline. Magnus, on topic `22e016eb8fc74777a2a08731cc9d460d`, 2026-12-15: "agreed".
6. **Offline partitions: the public API:** settled, `IOrderingPartitions` with `TakeOffline` and `BringOnline`, the
   application telling Compze. Magnus, on the same topic, 2026-12-18: "OK".
7. **Offline partitions: whether to build them:** settled, in a second release, which this aigent runs. Magnus, on topic
   `2e4164eda6a94ac899f31f055b84c554`, 2026-12-18: "Separate releases… You'll run the second release too though right?"
8. **Whether an at-least-once tommand may keep its place in its partition:** settled, yes, when the partitioner names
   one, with no change to its registration; one it declines keeps no place. Magnus, on topic
   `85f24bb89994470ab93e194ac1776c7f`, 2026-12-18.

Found on the way, in today's code, each on a topic of its own:

- **An arriving tessage can be handled before its predecessor:** topic `09d3cbd7b33c43d99310123b5a80273a`, taken by
  compze-owner-rep. Fixed in Compze.Tessaging 0.52.2-alpha. See "How the line gets its order" above.
- **A tessage waiting to be tried again holds one of the inbox's 20 places:** topic `2d610459e2034c58a8c22291c1b58858`.
  Fixed in Compze.Tessaging 0.52.3-alpha. See "The mechanism" above.
