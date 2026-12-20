# Offline ordering partitions

An [ordering partition](ordering-partitions.md) can be taken offline. The endpoint then holds its tessages, unhandled,
until the application brings it back online, and handles its other partitions' tessages meanwhile. It is for tessages
that can't be handled for a while, for a reason the application knows and that retrying soon won't mend: such as the
messages for a recipient who is away.

[!code-csharp[](offline-ordering-partitions.cs#taking_partitions_offline)]

- **`IOrderingPartitions`** takes a partition offline with `TakeOffline`, and brings it back with `BringOnline`. An
  endpoint that declares an ordering partitioner has it in its container. Both take effect at once, and repeating a call
  changes nothing.
- **While a partition is offline,** the endpoint admits and stores its tessages as any other, and holds them in their
  order. It doesn't attempt to handle them: they have no failed handling attempts, and take none of the 20 places of the tessages it handles at
  once.
- **A handling attempt under way runs to its end.** If it fails, the tessage is held ahead of the others. A tessage waiting to be
  retried stops waiting, and is held.
- **Back online, its tessages are handled in their order,** behind the tessages the endpoint is about to handle then.
  So a tessage the partitioner returned null for that arrived while the partition was offline is handled before them.
- **The time a tessage is held doesn't count toward its failing time:** the endpoint's `RetryPolicy` measures only the
  time of its handling attempts and of its waits between them.
- **An at-least-once tommand in an offline partition is held too.** Back online, it is attempted once the time its
  registration's retry policy set for its next attempt has come.

## What the application does

- **It stores which partitions are offline.** Compze stores none of it. In each process of the endpoint, every partition
  is online until taken offline, so the application takes offline what it has stored as offline in its `OnClaimed` work,
  which runs before the endpoint handles anything.
- **In a unit of work, it calls `IOrderingPartitions` once the unit of work has committed,** with `OnCommittedSuccessfully`, as above.
- **A tessage that brings a partition back online must not be in it,** or it is never handled.
- **Its handlers cope with a partition taken offline during a handling attempt,** which runs to its end.
