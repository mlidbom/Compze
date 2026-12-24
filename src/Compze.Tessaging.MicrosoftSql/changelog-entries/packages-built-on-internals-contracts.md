- **Requires Compze.Infrastructure's packages at the versions that are built on Compze.Internals.Contracts.** Raise those that
  you pin together with Compze's:
  - the Compze.Internals.Sql and Compze.Sql packages 0.85.0-alpha (was 0.84.0-alpha). If you use the Compze.Sql testing
    packages, such as Compze.Sql.PostgreSql.Testing, raise the Compze.DbPool packages that you pin to 0.44.0-alpha too (was
    0.42.0-alpha).
  - Compze.Internals.TransactionsBX 0.80.0-alpha (was 0.79.0-alpha)
