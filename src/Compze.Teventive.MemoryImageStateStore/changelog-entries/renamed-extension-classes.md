- **Requires newer versions of the packages that Compze's other repositories release.** Nothing else changed in this package.
  Raise those that you reference yourself together with Compze's:
  - Compze.Internals.Logging 0.79.0-alpha (was 0.78.0-alpha)
  - Compze.Internals.TransactionsBX 0.83.0-alpha (was 0.82.0-alpha)
  - Compze.Tessaging.Abstractions 0.122.0-alpha (was 0.121.3-alpha)
- **If your own code uses Compze.Internals.Logging or Compze.Internals.TransactionsBX,** rebuild it. Some of their extension
  classes have new names, so an assembly that was built with an earlier version can throw a `TypeLoadException` at run time.
  Its source needs a change only where it names one of them. The changelogs of
  [Compze.Internals.Logging](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.Logging/CHANGELOG.md)
  and
  [Compze.Internals.TransactionsBX](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Internals.TransactionsBX/CHANGELOG.md)
  list them.
- **Raise all the packages released with Compze.Tessaging at once,** since each requires those of the others that it uses at
  exactly its own version.
- **If you store data in SQL Server, MySQL or PostgreSQL, raise the SQL packages too, all together.** A mix of old and new
  can throw a `TypeLoadException` at run time, and the restore may give no warning. The changelog of the package for your
  database, such as Compze.Teventive.MemoryImageStateStore.MySql, lists them.
