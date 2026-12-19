- **Breaking: the package holds only the domain database declarations,** `MySqlDomainDatabase(...)`, in
  `Compze.Sql.MySql.Wiring` as before. What Compze's MySQL backends share, the connection pool and connections, commands,
  schema and process locks, is Compze.Internals.Sql.MySql, which this package references.
