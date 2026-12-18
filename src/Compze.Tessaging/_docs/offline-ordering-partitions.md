# Offline ordering partitions

An [ordering partition](ordering-partitions.md) can be taken offline. The endpoint then keeps its tessages, untried,
until the application brings it back online, and handles its other partitions' tessages meanwhile. It is for tessages
that can't be handled for a while, for a reason the application knows and that retrying soon won't mend: such as the
messages for a recipient who is away.

[!code-csharp[](offline-ordering-partitions.cs#taking_partitions_offline)]

- **`IOrderingPartitions`** takes a partition offline with `TakeOffline`, and brings it back with `BringOnline`. An
  endpoint that declares an ordering partitioner has it in its container. Both take effect at once, and telling it what
  it already holds changes nothing.
- **While a partition is offline,** the endpoint admits and stores its tessages as any other, and keeps them in their
  order. It doesn't try them: they have no failed tries, and take none of the 20 places of the tessages it handles at
  once.
- **A try under way runs to its end.** If it fails, the tessage is kept ahead of the others. A tessage waiting to be
  tried again stops waiting, and is kept.
- **Back online, its tessages are handled in their order,** behind the tessages the endpoint is about to handle then.
  So a tessage the partitioner declined that arrived while the partition was offline is handled before them.
- **The time a tessage is kept doesn't count toward its failing time:** the endpoint's `RetryPolicy` measures only the
  time it was tried and waited to be tried again.
- **An at-least-once tommand in an offline partition is kept too.** Back online, it is tried once the time its
  registration's retry policy set for its next try has come.

## What the application does

- **It holds which partitions are offline.** Compze stores none of it. In each process of the endpoint, every partition
  is online until taken offline, so the application takes offline what it holds offline in its `WhenClaimed` work,
  which runs before the endpoint handles anything.
- **In a unit of work, it tells Compze once the unit of work has committed,** with `OnCommittedSuccessfully`, as above.
- **A tessage that brings a partition back online must not be in it,** or it is never handled.
- **Its handlers cope with a partition taken offline during a try,** which runs to its end.
