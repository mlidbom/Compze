- **A taggregate class that is only `IAsyncDisposable` can no longer be declared with a registration,** as an `IDisposable`
  one already couldn't. The container held every instance of such a class that the store built until the container was
  disposed.
