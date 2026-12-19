- **The unit of work moved to its own package, Compze.UnitOfWork,** into the namespace `Compze.UnitOfWork`:
  `IUnitOfWorkResolver`, `UnitOfWorkId` and the `ExecuteUnitOfWork` and `ExecuteUnitOfWorkAsync` runners. Reference
  Compze.UnitOfWork and add `using Compze.UnitOfWork;` where you use them. Compze.DependencyInjection no longer uses
  `System.Transactions`.
- **`ExecuteInIsolatedScope` and `ExecuteInIsolatedScopeAsync` are on `IScopeFactoryCE`,** in the same namespace as before,
  so calls to them don't change.
- **New: `RequireSynchronousDisposeMethodOfAllResolvedComponents` on `IScopeResolver`,** for a runner that must refuse a scope needing asynchronous
  disposal before its work ends, such as before it commits a transaction. It throws at once if the scope already owns a
  component that implements only `IAsyncDisposable`, and refuses such a component from then on. A factory result it
  refuses is disposed at once, and the scope's own `DisposeAsync` waits for that disposal before disposing the scope's
  other components and reports its failure. The scope's `Dispose` throws while that disposal is still running.
- **A refusal no longer names a runner:** it names the component and says to use the asynchronous form of the runner that
  runs the work.
