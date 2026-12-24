- **An exactly-once tevent is sampled as the outbox stores it:** in the wrapper it is published in. `Tessage` sampled it without one, so
  nothing guarded the wrapper. The check fails once, storing a new sample of each tevent you list: commit them. The samples stored
  before still read, and you may delete them.
- **Fixed: most of a taggregate's exactly-once tevents couldn't be sampled.** The check demanded a value in `TaggregateId`, which a tevent
  gets only as its taggregate publishes it. List them with `Tessage<TTaggregate>(tevent)` of the new package
  Compze.Teventive.Tessaging.Testing.
- **A tevent already in its publisher's own wrapper can be listed:** `Tessage(wrappedTevent)`.
