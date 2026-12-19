- **Breaking: renamed back to Compze.Internals.Sql.PostgreSql, from Compze.Sql.PostgreSql.** Internals marks a package for building
  Compze components, as this one is for their storage. Its namespaces are `Compze.Internals.Sql.PostgreSql.*`. The domain
  database declarations, `PgSqlDomainDatabase(...)`, stayed in Compze.Sql.PostgreSql, which applications reference and which
  references this package.
