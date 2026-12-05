> **Discontinued:** this is the last version of Compze.Sql.Sqlite.Testing. Compze no longer supports SQLite: it runs one writer at a time, so it could never be a fully supported persistence layer. Use Compze.Sql.MicrosoftSql.Testing for SQL Server, Compze.Sql.PostgreSql.Testing for PostgreSQL or Compze.Sql.MySql.Testing for MySQL.

# Compze.Sql.Sqlite.Testing

Test databases for Compze's named SQLite domain databases, from a [DbPool](https://www.nuget.org/packages/Compze.DbPool.Sqlite).

## Named domain databases in tests

`SqliteTestDatabases()`, for databases in files, and `SqliteMemoryTestDatabases()`, for in-memory databases, on the root registrar supply
pooled databases to named domain database declarations. Select the pool before declaring a named domain database. A late selection fails
during registration. Pass a reservation length or use the pool's default. Clones reuse the root's reservations.

```csharp
using Compze.Sql.Sqlite.Testing;
using Compze.Sql.Sqlite.Wiring;

IContainerBuilder builder = new MicrosoftContainerBuilder();
builder.Registrar.SqliteMemoryTestDatabases();
using var root = builder.Build();

var hub = root.CreateCloneContainerBuilder();
hub.Registrar.SqliteDomainDatabase("Hub");
using var container = hub.Build();
```
