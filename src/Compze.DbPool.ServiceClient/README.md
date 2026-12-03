# Compze.DbPool.ServiceClient

How the PostgreSQL, MySQL and SQL Server providers of [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool) reserve
their databases from a [DbPool service](https://www.nuget.org/packages/Compze.DbPool.Service). It has no public API: take a
dependency on the provider of your engine, such as [Compze.DbPool.PostgreSql](https://www.nuget.org/packages/Compze.DbPool.PostgreSql),
instead.

## Where the service is

The environment variable `COMPOSABLE_DBPOOL_SERVICE` names the machine the service runs on, and the port of its registry
server, such as `threadripper:7531`. Without it, the tests look for a service on their own machine, at port 7531.

## License

Apache-2.0
