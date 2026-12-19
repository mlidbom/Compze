- **Requires Compze.UnitOfWork 0.78.0-alpha, which Compze.Infrastructure releases from now on,** with no change to its
  package id. Also requires the new Compze.Internals.UnitOfWork, through which it takes part in units of work
  it didn't begin, and Compze.Internals.TransactionsBX, Compze's helpers for `System.Transactions`, which left
  Compze.Internals.SystemBX.
