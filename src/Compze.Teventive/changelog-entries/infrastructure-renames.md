- **Requires Compze.UnitOfWork and Compze.Internals.UnitOfWork at 0.80.0-alpha.** The public API of Compze.UnitOfWork is
  unchanged. Code that calls the participation extensions of Compze.Internals.UnitOfWork renames its calls:
  `IUnitOfWorkResolver.JoinAmbientTransaction`, `IUnitOfWorkResolver.FindManaging`, `UnitOfWorkId.Current`, which is a
  property now, and `UnitOfWorkId.TryReportPostCommitFailure`.
  See the [Compze.Internals.UnitOfWork changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/Compze.Internals.UnitOfWork/v0.80.0-alpha/src/Compze.Internals.UnitOfWork/CHANGELOG.md#0800-alpha).
