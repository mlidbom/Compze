# Compze.DbPool.MySql

Empty MySQL databases on demand for integration testing etc.

MySQL support for [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool).

## A pool

`IDbPool.MySql()` creates a pool whose databases come from the DbPool service the test project's build property `CompzeDbPoolService`
names, else the one on this machine. Each reservation name gets an empty database of its own; disposing the pool returns them.

```csharp
using Compze.DbPool;
using Compze.DbPool.MySql;

using var pool = IDbPool.MySql();
var connectionString = pool.ConnectionStringFor("orders");
```

For Compze's named domain databases, use [Compze.Sql.MySql.Testing](https://www.nuget.org/packages/Compze.Sql.MySql.Testing).
