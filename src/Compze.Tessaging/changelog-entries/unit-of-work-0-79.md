- **Breaking change. Upgrade Compze.UnitOfWork and Compze.Internals.UnitOfWork together to 0.79.0-alpha.**
  Replace `container.ExecuteUnitOfWork(...)` with `container.ScopeFactory.ExecuteUnitOfWork(...)` and recompile.
  Asynchronous calls already use the scope factory. See the
  [Compze.UnitOfWork changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.UnitOfWork/v0.79.0-alpha/src/Compze.UnitOfWork/CHANGELOG.md#0790-alpha).
