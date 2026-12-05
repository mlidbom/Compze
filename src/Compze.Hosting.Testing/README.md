# Compze.Hosting.Testing

This package provides two extensions for a test's dependency injection container.

- `CloneAndBuild()` builds a new container using the root's clone registrations.
- `DummyConfigurationParameterProvider()` registers a configuration provider that throws on lookup, for a test whose components should never read configuration.

## Using pooled databases

Reference `Compze.Sql.PostgreSql.Testing` and the DI adapter the application uses. With Microsoft DI a specification can write:

```csharp
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Sql.PostgreSql.Testing;
using Compze.Sql.PostgreSql.Wiring;

IContainerBuilder builder = new MicrosoftContainerBuilder();
builder.Registrar.PgSqlTestDatabases(TimeSpan.FromMinutes(30));
using var root = builder.Build();

var hub = root.CreateCloneContainerBuilder();
hub.Registrar.PgSqlDomainDatabase("Hub");
using var container = hub.Build();
```

Select the pool before any named domain database declaration on that root. A late selection throws during registration. The production database declaration uses the root's reservation for `Hub`. Dispose the root after its clones. The testing packages of the other databases, such as `Compze.Sql.MicrosoftSql.Testing`, supply `MsSqlTestDatabases()`, `MySqlTestDatabases()`, `SqliteTestDatabases()` and `SqliteMemoryTestDatabases()`.

Endpoint tests can compose `TestingEndpointHost` in `Compze.Tessaging.Hosting.Testing` with their chosen transport, serializers and database.

## Installation

```shell
dotnet add package Compze.Hosting.Testing
```

## License

Apache-2.0
