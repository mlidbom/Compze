- **Breaking: renamed back to Compze.Internals.Sql.Common, from Compze.Sql.Common,** whose last release is 0.72.0-alpha.
  Internals marks a package for building Compze components, as this one is for their storage. Its namespaces are
  `Compze.Internals.Sql.Common.*`. Applications declare their domain database with Compze.Sql.MicrosoftSql, .MySql or
  .PostgreSql, which reference it.
