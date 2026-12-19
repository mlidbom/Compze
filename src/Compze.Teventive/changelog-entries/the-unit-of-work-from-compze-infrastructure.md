- **Requires Compze.UnitOfWork 0.78.0-alpha, which Compze.Infrastructure releases from now on,** with its package id and
  namespaces unchanged. Its version no longer follows Compze's: an application that pins Compze.UnitOfWork, as in a
  Directory.Packages.props, takes the version Compze.Infrastructure releases, 0.78.0-alpha at the least. Also requires the
  new Compze.Internals.UnitOfWork, through which it takes part in units of work it didn't begin, and
  Compze.Internals.TransactionsBX, which Compze.Internals.SystemBX's helpers for `System.Transactions` moved to.
