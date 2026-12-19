- The interner gets its database from its host: `MySqlTypeIdInterner()` needs an `IMySqlTypeIdInternerDatabase` registered, which
  opens a new connection with the settings the interner adds, or `IMySqlTypeIdInternerDatabase.At(connectionString)`. Compze's
  SQL feature backends register it on the endpoint's domain database. `MySqlTypeIdInternerTables.CreationSql` gives the interner's tables for a host that creates its
  schema in one batch. It runs on Compze.TypeIdentifiers.Sql.*, copies of Compze.Sql for its own use, no longer on Compze.Sql.
