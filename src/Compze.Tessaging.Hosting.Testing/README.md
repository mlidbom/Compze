# Compze.Tessaging.Hosting.Testing

`TestingEndpointHost` hosts production endpoint declarations in a test. Each host tracks tessages in flight, uses a private interprocess registry for discovery, and surfaces unobserved background failures when disposed. Its endpoints are built on clones of a shared root.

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

Add the SQL layer and serializer of each persistence feature the declaration uses. A best-effort endpoint only needs its transport and serializers. To host over HTTP, use `Compze.Tessaging.Transport.AspNetCore` and register the chosen DI adapter's child-container host integration on the root.

The builder overload builds and owns the root. Give the host an already built container to keep the root and its databases across host restarts. Dispose it after the last host. Normal host disposal waits for tessages in flight and surfaces background failures. Use `DisposeWithoutWaitingForEndpointsToBeAtRestAsync()` for a test deliberately leaving work in flight. To wait for discovery among the host's endpoints, call `AwaitEndpointsHaveMetEachOtherAsync()` after starting.

A pure Typermedia client uses `TypermediaClient.Build` in its own container, the selected client transport (`NamedPipeEndpointTransportClient()` or `AspNetCoreEndpointTransportClient()`), and its own serializer and type mappings. Call `ConnectAsync(endpoint.Address!)` before navigating.

## Installation

```shell
dotnet add package Compze.Tessaging.Hosting.Testing
```

## License

Apache-2.0
