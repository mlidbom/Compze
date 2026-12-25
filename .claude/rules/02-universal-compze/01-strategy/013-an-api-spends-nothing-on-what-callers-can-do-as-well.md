# A Compze API spends nothing on what its callers can do equally well

Every caller pays for the processor time and memory that an API uses on each call, including callers that don't need
that work. So a Compze API does only the work that nearly every caller needs, and that callers couldn't do as cheaply
themselves. Magnus, 2026-11-17: "we should not do anything that costs CPU or memory that is not pretty certain to be
what the great majority of clients want and need. Even if it is the great majority, if they can do it themselves with
the same performance with a single call to a sort.... Then they should..."

- **A library can't know its callers' data sizes:** a store, an index's group or a batch may contain millions.
- **The usual case is sorting a result.** A caller that needs an order sorts the result itself, at the same cost, and a
  search sorts after filtering, when far less is left. An unordered result is a collection, such as
  `IReadOnlyCollection`, not a list: a list's positions imply an order, whatever its documentation says.
