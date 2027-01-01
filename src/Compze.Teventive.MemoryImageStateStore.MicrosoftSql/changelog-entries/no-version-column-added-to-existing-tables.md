- **Breaking: the store no longer adds the column `Version` to an existing table `MemoryImageStateStoreTaggregate`.** Only
  0.126.0-alpha does. A table created by an earlier version must therefore have been used by 0.126.0-alpha before this version
  uses it. The same applies to a database restored from a backup made before 0.126.0-alpha used it.
  - **Without the column,** the store's first use, and each later one, throws a `SqlException`:
    `Invalid column name 'Version'.`.
  - **Instead of running 0.126.0-alpha,** you can add the column yourself, which gives every row the version 1:
    `ALTER TABLE MemoryImageStateStoreTaggregate ADD Version int NOT NULL CONSTRAINT DF_MemoryImageStateStoreTaggregate_Version DEFAULT 1`.
