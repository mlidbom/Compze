# Compze.Tessaging.Hosting.Testing

`TestingEndpointHost` hosts production endpoint declarations in a test. Each host tracks tessages in flight, uses a private interprocess registry for discovery, and surfaces unobserved background failures when disposed: a test awaits the failures it expects. Its endpoints are built on clones of a shared root.

## Host an exactly-once endpoint

This example uses Microsoft DI, PostgreSQL, System.Text.Json and named pipes. Add the corresponding provider packages alongside this package: `Compze.DependencyInjection.Microsoft`, `Compze.Sql.PostgreSql.Testing`, `Compze.Tessaging.PostgreSql` and `Compze.Serialization.SystemTextJson`.

```csharp
var builder = new MicrosoftContainerBuilder();
builder.Registrar.PgSqlTestDatabases()
                 .SystemTextJsonTessagingSerializer()
                 .SystemTextJsonTypermediaSerializer();

await using var host = TestingEndpointHost.Create(
   builder, registrar => registrar.NamedPipeEndpointTransport(),
   TestingEndpointHost.DatabaseByEndpointId(PgSqlDomainDatabaseRegistrar.PgSqlDomainDatabase,
                                            PgSqlTessagingRegistrar.PgSqlTessagingSqlLayer));
var backend = host.RegisterEndpoint(new BackendEndpointDeclaration());
await host.StartAsync();
```

Select the pool on the root before declaring any named database. The production database declaration then draws connection strings from that pool. `DatabaseByEndpointId` uses the endpoint id as its reservation name. Distinct endpoints get distinct databases, and a restarted endpoint reopens its data for as long as that root lives. Supply a custom `configureDomainDatabase` binding for endpoints deliberately sharing a database.

A host created without `configureDomainDatabase` binds no database, and leaves the binding to the environment each exactly-once endpoint is registered in: a decorator of the host's `Environment`, which binds the endpoint's own in its `ConfigureDomainDatabase`. Registering an endpoint that nothing binds a database of fails, naming the missing declaration.

Add the SQL layer and serializer of each persistence feature the declaration uses. A best-effort endpoint only needs its transport and serializers.

The builder overload builds and owns the root. Give the host an already built container to keep the root and its databases across host restarts. Dispose it after the last host. Normal host disposal waits for tessages in flight and surfaces background failures. Use `DisposeWithoutWaitingForEndpointsToBeAtRestAsync()` for a test deliberately leaving work in flight. To wait for discovery among the host's endpoints, call `AwaitEndpointsHaveMetEachOtherAsync()` after starting.

## Check that something did not happen

When there is a specific outcome to await, awaiting it is the stronger test. To check that an offline ordering partition's handler was never tried, there is no such outcome. After sending the tommand, wait for the endpoints to come to rest, check the handler's try count, then bring the partition back online in the same host.

```csharp
await host.AwaitEndpointsAtRestAsync();
```

`TestingEndpointHost.AwaitEndpointsAtRestAsync` waits until no tessage is in flight in any endpoint of the host, including delivery, handling and queued tevent observations. It leaves the host running. If the timeout passes first (10 seconds by default), it throws an exception describing the outstanding work.

- For a best-effort tevent, the publisher's host waits for the transport acknowledgement or a drop. The subscriber acknowledges after handling. Its host counts the tevent from arrival through handling or dismissal, even if the connection ends meanwhile. A host running both endpoints waits for both.
- An inbox stops counting a tessage it keeps while its ordering partition is offline. Bringing the partition back online puts it in flight again.
- A tessage that keeps its place in the handling order stays in flight while it waits for another try. One set aside until its next try is due counts again when it rejoins the line.
- The endpoints stay at rest only while nothing else publishes or brings work back into flight.

## Await the failure a test expects

Disposing the host rethrows each failure of a tessage's handling that an endpoint marked failed. A test that means a tessage's handling to fail awaits that failure, which both specifies that it fails and keeps the host from rethrowing it:

```csharp
await sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new ShipOrderTommand(orderId));

var failure = await host.AwaitHandlingFailureOfAsync<ShipOrderTommand>();
//failure.Endpoint is the id of the endpoint that marked the tommand failed; failure.Exception is what its handling failed with.
```

- **An endpoint marks a tessage failed once its retry policy gives up on it,** so the wait includes the tries the policy makes. Give the endpoint a policy that gives up soon, such as `RetryPolicy.GiveUpAfter(TimeSpan.Zero)`.
- **The type matches as a subscription does:** an interface matches each tessage type that implements it, and an exactly-once tevent matches by its own type, whichever publisher wrapper it travels in.
- **Each failure is returned once, the earliest first,** and one that came before the call is returned at once. A test that expects several failures awaits each.
- **With no such failure within the timeout,** 30 seconds unless given, it throws a `TimeoutException` that lists the failures nothing awaited, and the tessages still being tried again.

## Await the fatal stop a test expects

An endpoint stops at once on a fatal failure of its own machinery, such as a tevent it can't deserialize, and its `Stopped` task faults with it. Disposing the host throws each such failure, so that a test fails when one of its endpoints stops in a way it didn't expect. A test that means an endpoint to stop so awaits the stop, which returns what the endpoint stopped on and keeps the host from throwing it:

```csharp
var fatalStop = await host.AwaitFatalStopOfAsync(subscriber);
//fatalStop is what the subscriber's Stopped task faulted with.
```

- **Only a stop the endpoint's own fatal failure started counts.** A stop that disposal or a call of `StopAsync` started is not one: the call that started it throws what it failed on, and awaiting it throws an `InvalidOperationException` once the endpoint has stopped.
- **When the endpoint hasn't stopped within the timeout,** 30 seconds unless given, it throws a `TimeoutException`.

## Give an endpoint the discovery its production composition gives it

Every endpoint registered in the host's `Environment` takes part in the host's private registry, and an endpoint discovers through exactly one registry. So an endpoint that should discover as it does in production, such as through another application's registry, runs in `EnvironmentWithoutItsEndpointRegistry` instead. It gives the endpoint everything `Environment` does but a place in the host's registry: the host's tracking of tessages in flight, the transport and the domain database. Decorate it with the endpoint's discovery, as the production composition decorates its production environment, and register the endpoint in the decorator:

```csharp
sealed class DiscoveringTheBackOffice(IEndpointEnvironment ofTheHost, IEndpointRegistry backOffice) : IEndpointEnvironment
{
   readonly IEndpointEnvironment _ofTheHost = ofTheHost;
   readonly IEndpointRegistry _backOffice = backOffice;

   public void Configure(EndpointBuilder endpointBuilder)
   {
      _ofTheHost.Configure(endpointBuilder);
      endpointBuilder.DiscoverEndpointsThrough(_backOffice);
   }

   public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) => _ofTheHost.ConfigureDomainDatabase(endpointBuilder);
}

var frontend = host.RegisterEndpoint(new FrontendEndpointDeclaration(),
                                     new DiscoveringTheBackOffice(host.EnvironmentWithoutItsEndpointRegistry, backOfficeRegistry));
```

Such an endpoint finds none of the host's other endpoints, and none of them finds it. `AwaitEndpointsHaveMetEachOtherAsync()` leaves it out: it awaits only the endpoints in the host's registry.

A pure Typermedia client uses `TypermediaClient.Build` in its own container, the selected client transport (`NamedPipeEndpointTransportClient()` or `TcpEndpointTransportClient()`), and its own serializer and type mappings. Call `ConnectAsync(endpoint.Address!)` before navigating.

## Stand in for an endpoint whose connections fail

To specify what a client does when its connection to an endpoint fails, give it the address of an `IEndpointThatFailsItsConnections`. It listens as an endpoint of the chosen transport does, serves nothing, and fails each connection a client opens to it in the way a `ConnectionFailure` says.

```csharp
await using var endpoint = IEndpointThatFailsItsConnections.ListeningOnANamedPipe(
   ConnectionFailure.BreakEachConnection,
   asEachClientConnects: () => serverProcess.Kill(entireProcessTree: true));

//Give endpoint.Address to the client under test, as it would get any endpoint's address.
```

`ListeningOverTcp(IPAddress.Loopback, ...)` listens over TCP instead.

- **`ConnectionFailure.BreakEachConnection`** breaks each connection as soon as the client has opened it, before the client could send anything over it, as a connection breaks when the endpoint's process ends. The client is told that nothing it asked for was done: a `TessageNotExecutedException`.
- **`asEachClientConnects`,** which is optional, runs as each client connects, before its connection fails: the moment for the test to act, such as ending the process the client would otherwise have reached.
- **Disposing the endpoint** stops it, and throws what failed meanwhile, such as `asEachClientConnects`.

The ways a connection can fail are Compze's to add, each a `ConnectionFailure` of its own.

## Where a host keeps its files

A host keeps its files, such as its endpoint registry, in a directory of the test process's own, `Compze/Tests/<process id>` under the temp folder. The test process deletes it, with everything in it, as it exits, so a test run leaves nothing behind in the temp folder; a process that is killed, or crashes, leaves its directory.

The tommand runner locks of its endpoints are the exception: every test process on the machine shares them, in `Compze/Tests/TommandRunners` under the temp folder, so that the next test process takes over an endpoint whose test process was killed while it ran, as when a debugger is stopped. A lock's files are deleted as it is released, and those a killed test process left, at another process's first take. The host keeps every endpoint's locks there, whatever environment the endpoint is registered in and however its database is bound, unless the endpoint declares a folder of its own with `ExactlyOnceEndpointBuilder.KeepTheTommandRunnerLocksIn`: never in `Compze/TommandRunners` in the local application data folder of the account running the tests, where the account's production endpoints keep theirs.

- **A file still open as the process exits can't be deleted on Windows,** such as one of a host that was never disposed. The process deletes the rest, and names what it left on standard error, which VSTest keeps in the run's TRX file.
- **A process the test process starts inherits the directory** through the environment variable `COMPZE_TEST_PROCESS_DIRECTORY`. Its own testing hosts keep their files there, beside those of the hosts it coordinates with, and it leaves deleting the directory to the test process.

## Installation

```shell
dotnet add package Compze.Tessaging.Hosting.Testing
```

## License

Apache-2.0
