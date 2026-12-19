- **Breaking: the package holds only the domain database declarations,** `MsSqlDomainDatabase(...)`, in
  `Compze.Sql.MicrosoftSql.Wiring` as before. What Compze's SQL Server backends share, the connection pool and connections, commands,
  schema and process locks, is Compze.Internals.Sql.MicrosoftSql, which this package references.
