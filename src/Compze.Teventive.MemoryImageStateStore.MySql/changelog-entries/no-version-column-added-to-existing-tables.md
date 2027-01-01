- **Breaking: the store no longer adds the column `Version` to an existing table `MemoryImageStateStoreTaggregate`.** Only
  0.126.0-alpha does. A table created by an earlier version must therefore have been used by 0.126.0-alpha before this version
  uses it. The same applies to a database restored from a backup made before 0.126.0-alpha used it.
  - **Without the column,** the store's first use, and each later one, throws a `MySqlException`:
    `Unknown column 'Version' in 'field list'`.
  - **Instead of running 0.126.0-alpha,** you can add the column yourself, which gives every row the version 1:
    `ALTER TABLE MemoryImageStateStoreTaggregate ADD COLUMN Version INT NOT NULL DEFAULT 1`.
- The package no longer references Compze.Internals.TransactionsBX itself. Compze.Teventive.MemoryImageStateStore, which it
  requires, still brings that package, at the same version.
