# Compze.Internals.TransactionsBX

For Compze internal use only. Do not take a direct dependency on this package.

Compze's helpers for `System.Transactions`, which Compze's unit of work, its frameworks and its SQL layers build on:

- **`TransactionScopeBX`:** transaction scopes that flow across awaits, at `IsolationLevel.ReadCommitted`, with Compze's
  timeout, and that say why a transaction aborted.
- **`TransactionBX`:** work to run when a transaction commits, or whenever it completes.
- **`VolatileTransactionParticipant` and `VolatileLambdaTransactionParticipant`:** participants in a transaction.
- **`AsyncWorkBeforeCommit`:** work a transaction's participants do asynchronously just before it commits.
