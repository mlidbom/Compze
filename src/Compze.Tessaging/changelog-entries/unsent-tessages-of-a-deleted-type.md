- **An exactly-once endpoint doesn't start while it still has to send a tessage whose type is gone from its code,** deleted or
  without its type mapping. It used to start, and then stopped itself once it came to that tessage: at once, or weeks later,
  when the endpoint the tessage was for ran again. The same goes for a scheduled tevent whose type is gone, which failed when
  it came due.
  - **An application that starts today may not start with this version.** That takes a tessage of a type you have deleted, which
    still waits in an endpoint's outbox or among its scheduled tevents, perhaps for an endpoint that is gone for good. Before
    you upgrade, look for such tessages with the queries in
    [Deleting a tessage type](https://compze.net/Compze/Tessaging/_docs/administration.html#deleting-a-tessage-type).
  - The error names each type, says how many tessages wait and for which endpoints, and what you can do: go back to the
    earlier version and let it send them, put the type back, or delete them, with the SQL that the error gives.
  - The endpoint sends and handles nothing before the check, so the earlier version can go on where it was.
  - The error also covers the received tessages that the endpoint hasn't handled yet, for whose types it already refused to start.
    It now names all that is missing at once.
  - A tessage marked failed, and one that is never sent since its receiver no longer handles its type, don't prevent the start.
- **An endpoint goes on sending when a tessage that its receiver already has is missing from its outbox,** as after someone
  deleted it. That can happen when the connection broke before the receiver could confirm that it had got the tessage. The
  endpoint used to stop itself at the next tessage for that receiver, at every start. It now logs a warning, and sends what
  follows. Each tessage still arrives once, and in order.
