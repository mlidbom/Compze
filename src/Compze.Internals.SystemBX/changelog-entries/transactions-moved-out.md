- **The helpers for `System.Transactions` moved to the package Compze.Internals.TransactionsBX,** which
  Compze.Infrastructure releases: `TransactionScopeBX`, `TransactionBX`, `VolatileTransactionParticipant`,
  `VolatileLambdaTransactionParticipant`, `AsyncWorkBeforeCommit` and `Testing.TransactionInterceptorExtensions`. A code
  file that uses them changes `using Compze.Internals.SystemBX.TransactionsBX;` to `using Compze.Internals.TransactionsBX;`.
  A project that uses them references Compze.Internals.TransactionsBX 0.78.0-alpha, unless it gets it through
  Compze.Tessaging or Compze.Teventive. `EnlistInAmbientTransactionUsageGuard` is no longer public: Compze.DocumentDb, its
  only user, keeps it.
