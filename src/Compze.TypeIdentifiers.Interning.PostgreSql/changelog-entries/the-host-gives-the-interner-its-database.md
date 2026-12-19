- The interner gets its database from its host: `PgSqlTypeIdInterner()` needs an `IPgSqlTypeIdInternerDatabase` registered, which
  opens a new connection with the settings the interner adds, or `IPgSqlTypeIdInternerDatabase.At(connectionString)`. Compze's
  SQL feature backends register it on the endpoint's domain database. `PgSqlTypeIdInternerTables.CreationStatements` gives the interner's tables for a host that creates its
  schema in one batch. It runs on Compze.TypeIdentifiers.Sql.*, copies of Compze.Sql for its own use, no longer on Compze.Sql.
