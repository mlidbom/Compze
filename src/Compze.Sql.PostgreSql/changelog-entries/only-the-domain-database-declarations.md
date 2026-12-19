- **Breaking: the package holds only the domain database declarations,** `PgSqlDomainDatabase(...)`, in
  `Compze.Sql.PostgreSql.Wiring` as before. What Compze's PostgreSQL backends share, the connection pool and connections, commands,
  schema and process locks, is Compze.Internals.Sql.PostgreSql, which this package references.
