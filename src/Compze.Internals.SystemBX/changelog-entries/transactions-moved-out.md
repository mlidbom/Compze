- **The helpers for `System.Transactions` moved to the package Compze.Internals.TransactionsBX,** in the namespace
  `Compze.Internals.TransactionsBX`: `TransactionScopeBX`, `TransactionBX`, `VolatileTransactionParticipant`,
  `VolatileLambdaTransactionParticipant`, `AsyncWorkBeforeCommit` and `Testing.TransactionInterceptorExtensions`.
  `EnlistInAmbientTransactionUsageGuard` is no longer public: Compze.DocumentDb, its only user, keeps it.
