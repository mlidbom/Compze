# Ordering partitions

An exactly-once endpoint handles its tessages one at a time, in the order they arrived. Often only some of them need
that order: an endpoint that maintains a read model of orders needs each order's tevents in order, but one order's tevents
can be handled at the same time as another's. An *ordering partition* is a set of tessages that the endpoint handles one
at a time, in the order they arrived, at the same time as the tessages of other partitions.

An endpoint declares its *ordering partitioner* on its builder: a function that names the partition of each tessage
whose handlers keep their place in the order, or declines it by returning `null`. Here, every tevent about an order is
in that order's partition:

[!code-csharp[](ordering-partitions.cs#declaring_an_ordering_partitioner)]

- **A partition's tessages are handled one at a time, in the order they arrived,** from every endpoint that sends them,
  and the endpoint itself.
- **Different partitions are handled at the same time,** up to 20 tessages at once. Their handlers run at the same
  time, so what they share in memory needs locking, and in the database they can wait for each other's locks.
- **A tessage that keeps failing blocks only its own partition,** until the endpoint's `RetryPolicy` gives up on it
  and marks it failed. The partition then goes on with the tessages behind it.
- **A tessage the partitioner declines keeps its place among all the others:** it is handled once every tessage that
  arrived before it and keeps its place has been, alone, and those that arrive after it wait for it. Declaring a
  partitioner gives up only the order between tessages of different partitions.
- **A tessage whose handlers all give up their place,** with `HandlingOrder.None`, is in no partition, and the
  partitioner isn't called for it.

## At-least-once tommands

The partitioner is called for an at-least-once tommand of a
[nontransactional handler](nontransactional-tommand-handlers.md) too:

- **One it puts in a partition keeps its place there** until it is handled or marked failed. The tessages of its
  partition that arrive after it wait for it, those of transactional handlers too. While it waits for its next attempt,
  it keeps its place, and the outside work of the tommands behind it waits.
- **Its handling attempts count against its registration's `MaximumConcurrentHandlingAttempts`,** not the 20, and its
  waits between attempts count against nothing.
- **One it declines keeps no place,** as in an endpoint without a partitioner: it runs whatever arrived before it.

So the outside work for one thing, such as handing an agent its messages, runs one tommand at a time, in the order the
tommands arrived, with no transaction held while it runs.

## Taking a partition offline

When a partition's tessages can't be handled for a while, for a reason the application knows, the application can take
the partition offline: the endpoint holds its tessages, unhandled, until it is back online. See
[Offline ordering partitions](offline-ordering-partitions.md).

## The partition's id

The partitioner returns an `OrderingPartitionId`, made from what the tessage concerns:

- **A `Guid`,** which converts to an `OrderingPartitionId` by itself, such as an order's id.
- **`OrderingPartitionId.FromEntityId(id)`,** for an `EntityId`, such as a taggregate's.
- **`OrderingPartitionId.Named(name)`,** for a thing with no `Guid` for an id, and for a partition that is no one thing's.

## What the partitioner must be

- **The same result for the same tessage,** for as long as the process runs. It reads nothing but the tessage, and does
  no input or output. The endpoint calls it once for each tessage, as the tessage takes its place in the order, and calls it
  again after a restart. A new deployment of the endpoint may partition differently: nothing stored holds a partition.
- **It sees a tommand, or a tevent as it was published,** without its publisher's wrapper.
- **It doesn't throw.** It decides the order the endpoint handles its tessages in, so one that throws is broken: the
  endpoint stops, on a fatal failure that `IEndpoint.Stopped` reports. Fix it, and start the endpoint again. A tessage
  whose body the endpoint can't read, as after a deployment that changed its class, isn't given to the partitioner: it
  keeps the place of one declined, and is marked failed at its first handling attempt.

## Choosing the partition

Name the partition after the widest thing whose tessages must stay in order for any of the endpoint's handlers. If one
handler needs a customer's tevents in order and another only an order's, the partition is the customer. Declaring a
partitioner changes how every handler of the tessages it names is run, the existing ones included.
