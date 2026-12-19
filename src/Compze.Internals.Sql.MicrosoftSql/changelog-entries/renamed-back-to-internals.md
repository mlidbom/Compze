- **Breaking: renamed back to Compze.Internals.Sql.MicrosoftSql, from Compze.Sql.MicrosoftSql.** Internals marks a package for building
  Compze components, as this one is for their storage. Its namespaces are `Compze.Internals.Sql.MicrosoftSql.*`. The domain
  database declarations, `MsSqlDomainDatabase(...)`, stayed in Compze.Sql.MicrosoftSql, which applications reference and which
  references this package.
