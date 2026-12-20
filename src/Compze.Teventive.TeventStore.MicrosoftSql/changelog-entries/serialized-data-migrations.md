- **A container that declares the tevent store's SQL layer checks the database's serialized data versions** as it first uses
  the database, and refuses a database that isn't at its build's versions, with a message that says what to do.
- **A migration of the domain database's serialized data is refused** by a migration program whose container declares the
  tevent store's SQL layer: the tevent store's serialized data can't be migrated yet.
- **Requires Compze.Internals.Sql 0.78.0-alpha (was 0.77.0-alpha), and Compze.Internals.Sql.SerializedData 0.78.0-alpha, a new dependency.**
