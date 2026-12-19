- **The first release: Compze's helpers for `System.Transactions`, out of Compze.Internals.SystemBX.** `TransactionScopeBX`,
  `TransactionBX`, `VolatileTransactionParticipant`, `VolatileLambdaTransactionParticipant`, `AsyncWorkBeforeCommit` and
  `Testing.TransactionInterceptorExtensions` moved here unchanged, into the namespace `Compze.Internals.TransactionsBX`: a
  code file that uses them needs `using Compze.Internals.TransactionsBX;`. `TransactionBX.OnCompletedWithoutCommitting`,
  which nothing used, is gone.
