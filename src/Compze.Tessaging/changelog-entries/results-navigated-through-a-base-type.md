- **Fixed: a tuery or a typermedia tommand navigated as one that returns a base type of its declared result returns the
  declared result, whole.** `IRemotableTuery<TResult>` and `IRemotableTypermediaTommand<TResult>` are covariant, so a tuery
  that declares a `Car` can be passed to `IRemotableTypermediaNavigator` as an `IRemotableTuery<Vehicle>`. The navigator
  read its result as a `Vehicle`: a base class with instances of its own came back without the members of `Car` and with
  no error, and an abstract class, an interface or `object` threw. A list navigated as a list of a base class did the
  same. Only the caller needs this version: what an endpoint sends is unchanged.
