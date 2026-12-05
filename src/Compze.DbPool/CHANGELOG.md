# Changelog

All notable changes to Compze.DbPool will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.13.0-alpha

- **The machine-wide reservations are kept in format v5, and the pool's databases are named `Compze_DbPool_v5_…`:** the interprocess object they are kept in takes its lock by its file now, so a pool of an earlier version, as in an older checkout on the same machine, takes another lock over the same file. Pools of the two versions share neither the reservations nor the databases.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **Removed `IDbPool.SetLogLevel`: DbPool no longer logs.** Its log of each reservation is gone. What it warned of, a pool never disposed and a SQLite database whose reset failed and was redone, it tells on standard error. A step toward DbPool's own fproj: Compze.DbPool no longer depends on Compze.Internals.Logging, Compze.Internals.SystemCE, Compze.Contracts or Compze.Underscore, only on Compze.Threading and Compze.Threading.Interprocess.
- **A pool never disposed can end the process:** with the AppContext switch `Compze.DbPool.FailFastOnAPoolNeverDisposed` on, as a test project turns it on with `<RuntimeHostConfigurationOption Include="Compze.DbPool.FailFastOnAPoolNeverDisposed" Value="true" />`, a pool that the garbage collector finalizes undisposed ends the process through `Environment.FailFast`, saying where the pool was created. A test run then fails on a pool that a test left undisposed. Without it, the pool is told of on standard error, and the process goes on.
- **Removed the `Compze.DbPool.SystemCE` namespace:** `IStrictlyManagedResource`, `StrictlyManagedResource<T>`, `StrictlyManagedResourceBase<T>` and `StrictlyManagedResources`, which DbPool used for its check of pools never disposed.
- **The BCL's exceptions in place of Compze.Contracts':** a reservation length of zero or less throws an `ArgumentOutOfRangeException`, a disposed pool an `ObjectDisposedException`, and a schema declared after its database was reserved an `InvalidOperationException`.
- **The pool is the interface `IDbPool`,** which each database's package creates, with no dependency injection container: `IDbPool.Sqlite()`, `IDbPool.SqliteMemory()`, `IDbPool.PgSql()`, `IDbPool.MySql()` and `IDbPool.MsSql()`, each taking an optional reservation length. `DeclareSchema` is public. A step toward DbPool's own fproj, with nothing from Compze but the Threading packages.
- **Removed:** `DbPoolRegistrar.DbPool()`, which registered the pool in a container; `TestDatabaseSchemas`, now in Compze.Sql.Testing; and the public types of the SQLite providers' machinery, `IDbPoolSqlLayer`, `DbPoolDatabase` and `DbPoolState`. Compze.DbPool no longer depends on Compze.DependencyInjection.

## 0.11.0-alpha

- **`TestDatabaseSchemas`:** whether a server's test database pool sets up the schemas of the databases it reserves for a root's named domain databases, `SetUpByThePool`, the default of `PgSqlTestDatabases`, `MySqlTestDatabases` and `MsSqlTestDatabases`, or leaves them to their users, as production does, `CreatedByTheirUsers`. A pool that sets them up sets each database up as it reserves it, with the tables of every container that uses the database, which each declares to the pool before then: an exactly-once endpoint as it is built, another container as it creates its schema manager. A container that declares tables a database lacks after its reservation, such as an endpoint of a host started after another host started on the same database, throws, naming `CreatedByTheirUsers`.
- **A test that changes the tables of a database the pool set up fails as its pool is disposed:** the DbPool service, from Compze.DbPool.Service 0.4.0-alpha on, refuses the return, naming the reservation, the database and the changes, and resets the database to no tables. A test that changes its tables on purpose needs `TestDatabaseSchemas.CreatedByTheirUsers`.

## 0.10.0-alpha

- **Removed `DbPool(DbPoolServiceAddress)`, `DbPool(TimeSpan, DbPoolServiceAddress)` and `DbPoolServiceAddress`,** which 0.9.0-alpha added: a pool's registration no longer names its DbPool service. Its PostgreSQL, MySQL and SQL Server databases come from the service the test project's build property `CompzeDbPoolService` names, which Compze.DbPool.ServiceClient 0.4.0-alpha brings, else from the one `COMPOSABLE_DBPOOL_SERVICE` names, else from the one on this machine. A breaking change, as an alpha's may be.

## 0.9.0-alpha

- **A pool's registration can name its DbPool service:** `DbPool(DbPoolServiceAddress service)` and `DbPool(TimeSpan reservationLength, DbPoolServiceAddress service)`, with `DbPoolServiceAddress.Parse("threadripper:7531")`, `DbPoolServiceAddress.At(host, port)` or `DbPoolServiceAddress.OnThisMachine`. Its PostgreSQL, MySQL and SQL Server pools then reserve from that service whatever `COMPOSABLE_DBPOOL_SERVICE` says, so an application can take the address from its own settings, and two pools in one process can use two services. Without it, a pool uses the variable, and else the service on its own machine, as before.

## 0.8.0-alpha

- **`DbPool.ConnectionStringForAsync`:** `ConnectionStringFor` for a caller that awaits it, which holds no thread while its database is reserved or prepared. Compze's asynchronous SQL code uses it for a test database's first asynchronous use.
- **A pool's provider decides where it reserves its databases.** The SQLite providers reserve from the state this machine's pools share, as before. The PostgreSQL, MySQL and SQL Server providers reserve from a DbPool service, Compze.DbPool.Service: see their changelogs.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.16.0-alpha (was 0.14.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- A failed reservation read preserves every pool's reservations and fails before a database is reset. The v4 state and database names keep these pools separate from older running pools.
- Disposing a pool reports an unreadable reservation file and releases its handles even when it cannot release the reservations.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Breaking:** `DbPool.ConnectionStringFor` accepts an optional cancellation token. `IDbPoolSqlLayer.ResetDatabase` and `EnsureDatabaseExistsAndIsEmpty` take that token. Cancelling a wait leaves other reservations alone. A pool that already owns a database keeps it for a later reset or disposal.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha), Compze.Threading.Interprocess 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Fixed: `DbPool.SetLogLevel` sets only that pool's log level.** It set every pool's in the process: the logger was a static field that each call replaced.
- **`registrar.DbPool(reservationLength)` registers a pool whose reservations last as long as its consumer says,** beside `registrar.DbPool()`, whose reservations last 65 seconds, or 10 minutes under a debugger. A reservation is how long, from a pool's first call for a reservation name, no other pool takes the database it reserved for that name: once it has passed, another pool may reserve the database and reset it, and the pool that held it throws when disposed.
- **Each pool keeps its own reservation length:** the length was kept in a field that every pool in the process shared, and that each pool set when it was created, so the pool created last decided the length of every pool's reservations.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.12.0-alpha (was 0.11.0-alpha), Compze.Internals.Logging 0.9.0-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.14.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha), Compze.Threading.Interprocess 0.12.0-alpha (was 0.11.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **A pool's calls for different reservation names no longer wait for each other's reservation and reset:** `DbPool.ConnectionStringFor` held the pool's lock while it reserved a database, which can wait 45 seconds for a free one, and while it reset it, which can take seconds on a busy server or wait for a lock someone holds on the database. The lock gave up after 30 seconds, so a call for another name, such as another endpoint of the same host starting at the same time, threw a lock timeout. Now the lock is held only to record the reservation; calls for the same name wait until its database is ready, and `Dispose` waits for the reservations still in progress. A database whose reset failed is reset again by the next call for its name, instead of being handed out as it was.
- **A pool that held a database past the end of its reservation throws when disposed,** naming each such database and how long it held it. A reservation lasts 65 seconds; once it has ended, another pool may reserve the database and reset it while it is still in use. That failed the database's users in ways that pointed elsewhere, such as an unknown database or a missing table, and only when another pool happened to take it. Now the overrun fails every time, at its source.
- **The reservations of a process that has exited are released at the next reservation, by any pool on the machine:** each reservation records the process it was made in, so a database a killed or crashed process held is free at once, not 65 seconds later.
- **The pool databases are named `Compze_DbPool_v3_0001` and on, and their reservations are kept apart from those of earlier versions:** an earlier version can't read the reservations this one keeps, and would replace them with none. So pools of the two versions, as in two checkouts of different ages on one machine, never share a database.
- **A SQL layer says how many databases the pools on a machine may create with it: `IDbPoolSqlLayer.MaximumNumberOfDatabases`,** 100 unless the layer says otherwise, as every layer allowed before. Each database the pools create stays, for reuse, so on a database server each one takes disk space for good; Compze.DbPool.Sqlite's in-memory layer allows many more.
- **A reservation that gives up waiting for a free database says why:** how many of the databases were reserved, by how many pools in how many processes, and that a pool waiting for a database keeps those it holds. So when pools that each wait for one more hold every database, none is released until their waits time out, however many databases there are: more tests held databases at once than there were databases. It said only "Have you missed disposing a database pool?", which sent the reader looking for a leak.
- **`DbPoolState.TryReserve` is internal:** only the pool reserves its databases.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.11.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.14.0-internal (was 0.12.0-internal), Compze.Threading.Interprocess 0.11.1-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.1-alpha

- **Depends on Compze.Threading.Interprocess instead of Compze.InterprocessObject, which is retired:** `IInterprocessObject<T>`, which it keeps its machine-wide state in, moved to Compze.Threading.Interprocess. Nothing public changes.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.10.0-alpha (was 0.9.0-alpha), Compze.Internals.SystemCE 0.12.0-internal (was 0.8.0-internal), Compze.Threading 0.14.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.Logging 0.7.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.0-internal), Compze.InterprocessObject 0.9.0-alpha (was 0.7.1-alpha), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.2-alpha

- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.2.1-alpha

- Refactoring.
- Version aligned with Compze.Internals.Sql.* 0.2.1-alpha.

## 0.1.0-alpha.3

- Initial pre-release
