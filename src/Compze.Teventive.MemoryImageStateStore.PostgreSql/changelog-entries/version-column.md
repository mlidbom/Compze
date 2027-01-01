- **Each row holds its taggregate's version,** in the new column `Version` of the table `MemoryImageStateStoreTaggregate`. The store
  adds the column to an existing table when it first uses the database, with the version 1 in every row, so the database user
  needs the right to alter the table at that start. An earlier version of Compze can still use the table afterwards, but it
  doesn't raise the version of what it changes.
