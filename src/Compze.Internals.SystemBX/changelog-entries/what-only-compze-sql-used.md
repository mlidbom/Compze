- **Breaking.** `IThrowOnReentrancyAsyncLock`, `TransactionBX.NoTransactionEscalationScope` and
  `TransactionBX.AllowDistributedTransactions` are gone: only Compze.Sql used them, and it has them now. A Compze database
  connection refuses a distributed transaction's two-phase commit whatever the process allows.
