- **An exactly-once endpoint doesn't start while it still has to send a tessage whose type is gone from its code,** deleted or
  without its type mapping. It used to start, and then stopped itself once it came to that tessage: at once, or weeks later,
  when the endpoint the tessage was for ran again. The same goes for a scheduled tevent whose type is gone, which failed when
  it came due.
  - **An application that starts today may not start with this version.** That takes a tessage of a type you have deleted, which
    still waits in an endpoint's outbox or among its scheduled tevents, perhaps for an endpoint that is gone for good. Before
    you upgrade, look for such tessages with the queries in
    [Deleting a tessage type](https://compze.net/Compze/Tessaging/_docs/administration.html#deleting-a-tessage-type).
  - The error names each type, says how many tessages wait and for which endpoints, and what you can do: go back to the
    earlier version and let it send them, put the type back, or delete them, with the SQL that the error gives. For a tevent
    scheduled before you upgrade, it can have the type's id in place of the name.
  - The endpoint sends and handles nothing before the check, so the earlier version can go on where it was. If the new
    process took the endpoint over from the earlier version's, that one has stopped: start it again.
  - The error also covers the received tessages that the endpoint hasn't handled yet, for whose types it already refused to start.
    It now names all that is missing at once.
  - A tessage marked failed doesn't prevent the start, nor does one that the endpoint has already given up sending, since its
    receiver came back no longer handling its type.
- **An endpoint goes on sending when a tessage that its receiver already has is missing from its outbox,** since someone deleted
  it. It used to stop itself at the next tessage for that receiver, at every start. It now logs a warning, and sends what
  follows. Each tessage still arrives once, and in order. This concerned:
  - tessages that were delivered. The error of a
    [migration of a domain database](https://compze.net/docs/serialized-data/migrating-a-domain-database.html) suggests deleting
    those whose type is no longer mapped, and that could stop the endpoint;
  - tessages that the receiver had got, while the connection broke before it could confirm that.
