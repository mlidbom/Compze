- **Breaking.** `Abstractions.IScope` now implements `System.IAsyncDisposable`. Asynchronous units of work and isolated
  scopes await disposal. Synchronous disposal of a container or scope refuses before disposing anything if it owns
  a Compze component that only implements `System.IAsyncDisposable`. Use `await using` or call
  `IAsyncDisposable.DisposeAsync`. For components that implement both interfaces, synchronous disposal calls
  `IDisposable.Dispose` on the calling thread.
- Use `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync` or `IScopeFactoryUnitOfWorkRunner.ExecuteInIsolatedScopeAsync`
  for work that may create an async-only component in its scope. The synchronous runner cannot release that scope.
  It preserves the original error if the work fails and throws after completion otherwise. A transaction can already
  have committed when disposal is refused.
