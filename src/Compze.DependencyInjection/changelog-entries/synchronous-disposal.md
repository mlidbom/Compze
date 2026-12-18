- **Breaking.** `Abstractions.IScope` now implements `System.IAsyncDisposable`. Asynchronous units of work and isolated
  scopes await disposal. Synchronous disposal of a container or scope refuses before disposing anything if it owns
  a Compze component that only implements `System.IAsyncDisposable`. Use `await using` or call
  `IAsyncDisposable.DisposeAsync`. For components that implement both interfaces, synchronous disposal calls
  `IDisposable.Dispose` on the calling thread.
