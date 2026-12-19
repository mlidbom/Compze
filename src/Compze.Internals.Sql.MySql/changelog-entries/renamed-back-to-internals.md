- **Breaking: renamed back to Compze.Internals.Sql.MySql, from Compze.Sql.MySql.** Internals marks a package for building
  Compze components, as this one is for their storage. Its namespaces are `Compze.Internals.Sql.MySql.*`. The domain
  database declarations, `MySqlDomainDatabase(...)`, stayed in Compze.Sql.MySql, which applications reference and which
  references this package.
