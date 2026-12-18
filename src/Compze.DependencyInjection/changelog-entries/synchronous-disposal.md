- **Breaking.** `Abstractions.IScope` now implements `System.IAsyncDisposable`. Asynchronous units of work and isolated
  scopes await disposal. Synchronous disposal of a container or scope refuses before disposing anything if it owns
  a Compze component that only implements `System.IAsyncDisposable`. Use `await using` or call
  `IAsyncDisposable.DisposeAsync`. For components that implement both interfaces, synchronous disposal calls
  `IDisposable.Dispose` on the calling thread.
- Use `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync` or `IScopeFactoryUnitOfWorkRunner.ExecuteInIsolatedScopeAsync`
  for work that may create an async-only component in its scope. The synchronous unit of work refuses before
  commit and rolls back. A failure of the work itself takes precedence. A transaction completion callback that
  first requests such a component fails at resolution and cannot undo a commit. Cleanup can finish in the
  background. Asynchronous container disposal awaits it. Synchronous container disposal refuses while it is
  pending. Both report cleanup failures.
