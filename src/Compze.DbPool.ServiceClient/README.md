# Compze.DbPool.ServiceClient

How the PostgreSQL, MySQL and SQL Server providers of [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool) reserve
their databases from a [DbPool service](https://www.nuget.org/packages/Compze.DbPool.Service). Take a dependency on the
provider of your engine, such as [Compze.DbPool.PostgreSql](https://www.nuget.org/packages/Compze.DbPool.PostgreSql), rather
than on this package: its one public type is the exception below.

## Where the service is

The environment variable `COMPOSABLE_DBPOOL_SERVICE` names the machine the service runs on, and the port of its registry
server, such as `threadripper:7531`. Without it, the tests look for a service on their own machine, at port 7531.

An application that keeps the address in its own settings names it in the pool's registration, which then reserves from that
service whatever the variable says:

```csharp
var service = DbPoolServiceAddress.Parse(settings.DbPoolService);
root.Registrar.DbPool(service)
              .PgSqlDbPoolSqlLayer();
```

When no service is found on the test's own machine and one is installed there, as the Windows service or the scheduled task
`Compze.DbPool.Service`, the message says how to start it.

## When there is no service

The first time a process looks for the service, a reservation that finds none fails within a few seconds with
`DbPoolServiceNotFoundException`: at once when the machine's name doesn't resolve or nothing listens at the address, and
after 5 seconds when a registry server answers there but no DbPool service announced itself in it. The message says which,
and how to start a service. Catch it to tell your own users how to start the service you use. Once the process has found
the service, it waits 30 seconds for one that restarts.

## License

Apache-2.0
