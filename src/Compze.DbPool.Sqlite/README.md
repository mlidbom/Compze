# Compze.DbPool.Sqlite

Empty SQLite databases on demand for integration testing etc.

SQLite support for [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool).

## A pool

`IDbPool.Sqlite()` creates a pool of SQLite databases in files, which every pool on the machine shares; `IDbPool.SqliteMemory()` one of
in-memory databases. Each reservation name gets an empty database of its own; disposing the pool returns them.

```csharp
using Compze.DbPool;
using Compze.DbPool.Sqlite;

using var pool = IDbPool.SqliteMemory();
var connectionString = pool.ConnectionStringFor("orders");
```

For Compze's named domain databases, use [Compze.Sql.Sqlite.Testing](https://www.nuget.org/packages/Compze.Sql.Sqlite.Testing).
