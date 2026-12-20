- **A migration of the domain database's serialized data migrates the memory image state store,** whose SQL layer a migration
  program's container declares: it takes the store's tables, as a memory image does, and is refused while a memory image or a
  batch holds them; it is refused when a row's taggregate class isn't mapped; and it rewrites each row's snapshot, read at the
  versions the database is at, as the store writes it now. A memory image's load cache then reads each rewritten row again.
- **A container that declares the store's SQL layer checks the database's serialized data versions** as it first uses the
  database, and refuses a database that isn't at its build's versions, with a message that says what to do.
- **Requires Compze.Internals.Sql 0.78.0-alpha (was 0.77.0-alpha), and Compze.Internals.Sql.SerializedData 0.78.0-alpha, a new dependency:** what a store's migrator implements.
