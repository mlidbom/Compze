- Requires Compze.Internals.Sql.Common and Compze.Internals.Sql.MicrosoftSql 0.76.0-alpha (previously 0.75.0-alpha).
- Compze.Internals.TypeIdentifiers.Interning and Compze.Internals.TypeIdentifiers.Interning.MicrosoftSql 0.71.0-alpha
  replace Compze.TypeIdentifiers.Interning and Compze.TypeIdentifiers.Interning.MicrosoftSql 0.70.1-alpha.
  Update any direct references and namespace imports. Applications still declare the SQL Server domain database
  before the SQL layer, which registers the interner on that database.
