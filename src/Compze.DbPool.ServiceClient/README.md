# Compze.DbPool.ServiceClient

How the PostgreSQL, MySQL and SQL Server providers of [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool) reserve
their databases from a [DbPool service](https://www.nuget.org/packages/Compze.DbPool.Service). Take a dependency on the
provider of your engine, such as [Compze.DbPool.PostgreSql](https://www.nuget.org/packages/Compze.DbPool.PostgreSql), rather
than on this package: its one public type is the exception below.

## Where the service is

A test project names the machine its service runs on, and the port the service listens at, in the build property
`CompzeDbPoolService`: in its project file, or in a `Directory.Build.props` for every project of a repository.

```xml
<PropertyGroup>
  <CompzeDbPoolService>192.168.0.11:7531</CompzeDbPoolService>
</PropertyGroup>
```

This package's build file puts the setting in the project's `runtimeconfig.json`, so it goes wherever the test assembly goes,
and a test project that references the package through a provider gets it too. Without it, the tests look for a service on
their own machine, at port 7531. A setting that isn't `host:port` fails the pool's creation, naming where it came from.

A setting committed to a repository applies on every machine that builds it, CI's too. Where CI runs a service of its own, set
it only outside CI, such as with `Condition="'$(GITHUB_ACTIONS)' != 'true'"` on the property, or in a file each developer keeps
out of git, imported from `Directory.Build.props`.

When no service is found on the test's own machine and one is installed there, as the Windows service or the scheduled task
`Compze.DbPool.Service`, the message says how to start it.

## When there is no service

The first time a process looks for the service, a reservation that finds none fails within a few seconds with
`DbPoolServiceNotFoundException`: at once when the machine's name doesn't resolve, nothing listens at the address, or what
answers there is no DbPool service of this version, and after 5 seconds when nothing answers the connect. The message says
which, and how to start a service. Catch it to tell your own users how to start the service you use. Once the process has
found the service, it waits 30 seconds for one that restarts.

## The protocol

A pool and its service talk over TCP: a connection for each request, which carries the request and the service's answer,
each a JSON message after its length. Each request names its protocol version, and a client and a service of different
versions refuse each other, saying so: upgrade this package and the service together. The synchronous reservation, as a
test's first `ConnectionStringFor`, needs no thread-pool thread at all: it connects, writes and reads with blocking sockets,
whose own timeouts end a wait for a service that stops answering.

## License

Apache-2.0
