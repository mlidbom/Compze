- **Tessaging no longer rejects a taggregate's tevent.** `IUnitOfWorkTeventPublisher` and `IIndependentTeventPublisher` threw an
  `ArgumentException` for one, as did `TommandHandlerResult`. They now publish or schedule it like any other tevent, and its
  subscribers are told of a change that no taggregate made. Compze.Teventive's build warning CompzeTeventive0007 (a taggregate's tevent
  is published from outside the taggregate) still warns of it, except of a tevent held as an `ITevent`, or in code built without the
  analyzer.
