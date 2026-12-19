# Compze.Internals.UnitOfWork

For Compze internal use only. Do not take a direct dependency on this package.

What Compze's frameworks need of [Compze.UnitOfWork](https://www.nuget.org/packages/Compze.UnitOfWork) to take part in
units of work that they didn't begin. A consumer runs its work with `ExecuteUnitOfWork` and is handed its
`IUnitOfWorkResolver`, and never needs this package.

- **`IUnitOfWorkResolver.ThatBegan(transaction)`:** the unit of work whose runner began a transaction.
- **`IUnitOfWorkResolver.InTheAmbientTransaction(scopeResolver)`:** a caller's scope as a unit of work, paired with the
  ambient transaction.
- **`UnitOfWorkId.OfTheAmbientTransaction()`:** the identity of the ambient transaction's unit of work.
- **`UnitOfWorkId.TryReportAfterCommit(failure)`:** has the runner throw a failure once its committed transaction has
  finished notifying everything that takes part in it.
