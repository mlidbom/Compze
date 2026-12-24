- **Fixed: on Windows, opening a PostgreSQL connection over TLS could, rarely, fail with an `NpgsqlException` when you
  cancelled it,** instead of throwing an `OperationCanceledException`. The fix is in Compze.Internals.Sql.Common, whose
  [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Sql.Common/CHANGELOG.md)
  has the details.
- **Requires 0.86.1-alpha (was 0.86.0-alpha) of Compze.Internals.Sql.Common, Compze.Internals.Sql.PostgreSql and
  Compze.Internals.Sql.SerializedData.** Raise at the same time, if you use them, Compze.Sql.PostgreSql and
  Compze.Sql.PostgreSql.Testing, which require exactly that version too. The second also brings in Compze.DbPool
  0.46.1-alpha (was 0.44.0-alpha).
- **Raise the packages released with Compze.Tessaging to 0.118.0-alpha too, all at once,** since each requires those of
  the others that it uses at exactly its own version: Compze.Tessaging, Compze.Tessaging.Abstractions,
  Compze.Tessaging.MicrosoftSql, Compze.Tessaging.MySql, Compze.Tessaging.PostgreSql, Compze.Tessaging.Hosting.Testing,
  Compze.Hosting and Compze.Hosting.Testing. Compze.Tessaging's
  [changelog](https://github.com/mlidbom/Compze.Tessaging/blob/main/src/Compze.Tessaging/CHANGELOG.md) says what to
  change in your code.
