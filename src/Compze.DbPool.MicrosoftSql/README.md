# Compze.DbPool.MicrosoftSql

Empty SQL Server databases on demand for integration testing etc.

SQL Server support for [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool).

## A pool

`IDbPool.MsSql()` creates a pool whose databases come from the DbPool service the test project's build property `CompzeDbPoolService`
names, else the one on this machine. Each reservation name gets an empty database of its own; disposing the pool returns them.

```csharp
using Compze.DbPool;
using Compze.DbPool.MicrosoftSql;

using var pool = IDbPool.MsSql();
var connectionString = pool.ConnectionStringFor("orders");
```

For Compze's named domain databases, use [Compze.Sql.MicrosoftSql.Testing](https://www.nuget.org/packages/Compze.Sql.MicrosoftSql.Testing).
