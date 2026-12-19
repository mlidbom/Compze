- **A unit of work can have a transaction timeout of its own:** `IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWorkAsync(action,
  transactionTimeout)`, for work that runs longer by design, or must end sooner.
- Requires Compze.Internals.TransactionsBX in place of Compze.Internals.SystemBX.
