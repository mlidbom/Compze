- **Raise all of these that you use together.** A mix of old and new can throw a `TypeLoadException` at run time, and the
  restore may give no warning:
  - Compze's packages, all at this version
  - Compze.Internals.Sql.Common, Compze.Internals.Sql.PostgreSql and Compze.Internals.Sql.SerializedData 0.87.0-alpha (was
    0.86.1-alpha), which this package requires
  - Compze.Sql.PostgreSql, Compze.Sql.PostgreSql.Testing and Compze.Sql.Testing 0.87.0-alpha (was 0.86.1-alpha)
  - Compze.Internals.TypeIdentifiers.Interning.PostgreSql 0.75.0-alpha (was 0.74.0-alpha), which this package requires
  - Compze.Tessaging.PostgreSql 0.122.0-alpha (was 0.121.3-alpha). Raise all the other packages released with it at the same
    time, since each requires those of the others that it uses at exactly its own version.
- **The exception comes from a renamed class.** Compze.Internals.Sql.PostgreSql 0.87.0-alpha renamed
  `NpgsqlCommandParameterExtensions` to `NpgsqlCommandParameterBX`. A package that was built with the old one throws it when
  it runs a command with parameters, and the message names
  `Compze.Internals.Sql.PostgreSql.Commands.NpgsqlCommandParameterExtensions`. Nothing else changed in this package.
- **If your own code uses Compze.Internals.Sql.PostgreSql,** rebuild it. Its source needs a change only where it names the
  class. The
  [changelog](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Sql.PostgreSql/CHANGELOG.md) of
  Compze.Internals.Sql.PostgreSql has the details.
