# Let a test choose its providers in code

> **Compze dropped its HTTP transport, Compze.Tessaging.Transport.AspNetCore, on 2026-12-05** (Magnus, topic
> `4a831db160a2428ea3f79264dad43fb2`). What this document says of HTTP and ASP.NET Core is history.
>
> **Compze dropped SQLite on 2026-12-05** (Magnus, topic `951281e7ff5a40c38209d6e6dc842746`): the pluggable components
> `Sqlite` and `SqliteMemory`, and Compze's SQLite packages. What this document says of SQLite is history.

**Design and implementation for Magnus · 1 December 2026 · based on Compze `5af7b5474`**

Give each existing `Compze.DbPool.<provider>` package one registration for using its pool as the source of named domain databases. A PostgreSQL specification can then use its ordinary Microsoft container builder, call `PgSqlTestDatabases`, and run the very same `PgSqlDomainDatabase` declaration as production. Its two direct package choices are `Compze.DependencyInjection.Microsoft` and `Compze.DbPool.PostgreSql`. It can do this without a hosting package, a serializer, a transport, xUnit, or a matrix file.

**Implementation baseline.** The branch includes main at `d3054f878`. The first increment adds the five pool registrations beside the legacy path. The SQL packages share one internal lookup, `PooledDatabases`, so production database declarations and their configuration provider retain their existing contract.

**New published packages: zero.** There are already four separately installable pool implementations, four DI implementations, two serializer implementations and a separate ASP.NET Core transport. The work is to make those boundaries hold through registration and restore. The cost is a change to the named-database wiring in the four SQL packages and a breaking alpha upgrade for callers of the two testing packages.

## What brought the providers in before the split

At the design baseline Cloyt hit this through `Compze.Hosting.Testing → Compze.DbPool.MicrosoftSql → Compze.Sql.MicrosoftSql → Microsoft.Data.SqlClient 6.1.3 → System.Security.Cryptography.Pkcs 9.0.4`. Its build treats warnings as errors. Compze now pins Pkcs 11.0.0 on the SQL Server path. Cloyt's PostgreSQL specification still restores SqlClient. Fixing the advisory and removing that dependency are separate outcomes. [SQL Server package](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Sql.MicrosoftSql/Compze.Sql.MicrosoftSql.csproj)

| Published package | What its references and code select |
|---|---|
| `Compze.Hosting.Testing` | All four `Compze.DbPool.*` and `Compze.Sql.*` families, all four DI builders **and** their four host integrations, both serializer packages, Tessaging and its ASP.NET Core transport. It also declares the `Microsoft.AspNetCore.App` framework reference. Its constructor installs testing overrides for every SQL engine. The first call that needs a pool chooses its implementation **and registers five feature serializers**. |
| `Compze.Tessaging.Hosting.Testing` | Direct references to all four providers for SQL, DocumentDb, Tessaging, TeventStore and type-id interning. It also references the ASP.NET Core transport and inherits every choice above through `Compze.Hosting.Testing`. `TestingEndpointHost.Create(rootContainer)` still consults the ambient transport and SQL choices when building an endpoint. `TypermediaTestClient.ConnectToAsync` consults DI, transport and serializer even for a client with no database. |

These are the only publishable sprojs whose Compze dependency closure contains every SQL or DI provider, and the only two carrying both Compze serializers. Named pipes live in `Compze.Tessaging` itself, so the HTTP transport also carries named-pipe code through its dependency on Tessaging. That direction introduces no second transport driver. Both testing sprojs still contain conditional package-only FlexRef entries for old `Compze.Internals.Sql.*` ids, and the lower one for `Compze.Internals.Serialization.Newtonsoft`. Remove obsolete entries when cutting the edges and inspect the packed result. [Lower testing sproj at the design baseline](https://github.com/mlidbom/Compze/blob/5af7b5474/src/Compze.Hosting.Testing/Compze.Hosting.Testing.csproj) · [Tessaging testing sproj at the design baseline](https://github.com/mlidbom/Compze/blob/5af7b5474/src/Compze.Tessaging.Hosting.Testing/Compze.Tessaging.Hosting.Testing.csproj)

On the repository side, `Compze.Tests.Infrastructure` directly references every DbPool provider. Its `0.0.0-not-published-to-nuget` version permits local packing for focused solutions. `Compze.DbPool.Tests`, `Compze.Sql.InternalSpecifications`, `Compze.Tests.CodePolicies` and `Compze.Tests.Integration` also directly reference all four SQL families in some form. `Compze.DependencyInjection.Specifications` references all four DI implementations. These references serve tests that exercise or inspect the providers.

## A PostgreSQL consumer

```csharp
using Compze.DbPool.PostgreSql;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Sql.PostgreSql.Wiring;

IContainerBuilder builder = new MicrosoftContainerBuilder();
builder.Registrar.PgSqlTestDatabases(TimeSpan.FromMinutes(30));
using var root = builder.Build();

var hub = root.CreateCloneContainerBuilder();
hub.Registrar.PgSqlDomainDatabase("Hub");   // the production declaration
using var container = hub.Build();
```

Calling `PgSqlTestDatabases()` uses the ordinary `DbPool()` reservation length, including its debugger behavior. A test with one container can call `PgSqlDomainDatabase("Hub")` on the same builder before building. A test needing only explicit pool reservations can continue to call `DbPool(...).PgSqlDbPoolSqlLayer()` and `IDbPool.DatabaseFor` as it does today. Only the new registration opts the root into redirecting named domain databases. Feature registrations such as `PgSqlDocumentDbSqlLayer()` and `SystemTextJsonDocumentDbSerializer()` belong to the consumer that uses the feature.

### Public API for naming review

Each SQL method is an extension on `IComponentRegistrar`, returns `IComponentRegistrar`, and lives on the provider's existing DbPool registrar class. Give each a parameterless overload and a `TimeSpan reservationLength` overload, matching `DbPoolRegistrar.DbPool`. Each installs the pool, its SQL layer and the source of named database connection strings in one call.

| Package suffix | Existing declaring type | Proposed member |
|---|---|---|
| `MicrosoftSql` | `MicrosoftSqlDbPoolRegistrar` | review-naming: `MsSqlTestDatabases` |
| `MySql` | `MySqlDbPoolRegistrar` | review-naming: `MySqlTestDatabases` |
| `PostgreSql` | `PgSqlDbPoolRegistrar` | review-naming: `PgSqlTestDatabases` |
| `Sqlite` | `SqliteDbPoolRegistrar` | review-naming: `SqliteTestDatabases` |
| `Sqlite` | `SqliteMemoryDbPoolRegistrar` | review-naming: `SqliteMemoryTestDatabases` |

**Register once on the root, before declaring any named database or building clones.** The explicit root operation rejects a clone, a second pool selection, a root already configured with the low-level pool API, and a root whose named domain database declaration has already selected application configuration. The last case throws at registration, even with a real configuration provider installed. An explicit SQLite file selects neither source. Repeated *use* of the selection is ordinary operation. Each endpoint can declare its database, different reservation names can coexist, and the same name on siblings continues to select the same reservation. A fresh root owns its own reservations. Disposing an endpoint releases its own resources. Disposing the root releases the databases.

**Inside the four SQL packages.** The existing SQL registrars already have a branch for named connection strings. Replace their testing overrides with one internal source of the root's pooled databases in `Compze.Sql.Common._internal`, `PooledDatabases`. It holds the chosen provider identity and a function from reservation name to the database's connection source. Each DbPool leaf supplies its existing ADO.NET connection type as the identity (for example, `typeof(NpgsqlConnection)`) and registers a factory that takes the pool and supplies `pool.DatabaseFor`: since DbPool 0.22.0-alpha a pool supplies connections, never a connection string. Both sides already reference that driver. Sql.Common needs only the BCL `Type`. When cloning, continue to delegate that singleton and the existing DbPool/SQL-layer singletons to the root. Creating the root reserves no database.

For a named declaration, the SQL registrar sees whether that source is registered. If so, its normal connection-pool factory obtains connection strings from it. The source checks the requesting engine before requesting a reservation, so a mismatched declaration fails without consulting production configuration or opening a connection. With no source the registrar takes its existing production path. Only this narrow lookup changes. SQLite must continue to construct `SqliteDomainDatabase.ByConnectionStringName` with the lookup function, including for derived names such as `Accounts.TypeIdInterner`. Its explicit `FileInfo` overload must continue to use the supplied file and its sibling files, even in a pooled root. The test-specific type is internal, shared by shipping libraries through `InternalsVisibleTo`. Implementation used in one assembly alone belongs in `_private`. [Production lookup](https://github.com/mlidbom/Compze.Infrastructure/blob/main/src/Compze.Sql.PostgreSql/Wiring/PgSqlDomainDatabaseRegistrar.cs) · [SQLite declarations](../../../Compze.Sql.Sqlite/Wiring/SqliteDomainDatabaseRegistrar.cs) · [Pool ownership](https://github.com/mlidbom/Compze.DbPool/blob/main/src/Compze.DbPool/_internal/DbPool.cs)

### Hosts and pure clients

Preserve the behavior a testing host supplies that production composition cannot supply on its own. It owns a private registry and the tessages-in-flight tracker, clones a common root for each endpoint, and surfaces unobserved background failures on disposal. Give its existing `Create` sname two explicit overloads:

```csharp
// review-naming: TestingEndpointHost.Create overloads and the public parameter snames
static TestingEndpointHost Create(IContainerBuilder rootBuilder,
                                  Action<IComponentRegistrar> registerTransport,
                                  Action<ExactlyOnceEndpointBuilder>? configureDomainDatabase = null)
static TestingEndpointHost Create(IDependencyInjectionContainer rootContainer,
                                  Action<IComponentRegistrar> registerTransport,
                                  Action<ExactlyOnceEndpointBuilder>? configureDomainDatabase = null)
```

The first builds and owns the root. The second borrows the caller's root, including across host restarts. Apply transport through `EndpointBuilder.ConfigureTransport`. The exactly-once environment passes the existing typed builder to `configureDomainDatabase`. The standard binding, **review-naming: `TestingEndpointHost.UseDatabasePerEndpointId`**, supplies the durable endpoint id as the pool reservation name. Distinct endpoints remain isolated and an endpoint restarted on the same live root reopens its data. A custom binding can explicitly join two endpoints to the same database. A best-effort host needs no persistence callback or pool. An exactly-once declaration without a binding fails at composition. Continue decorating `host.Environment` for tests in which two endpoints deliberately share another key. Serializers for the chosen features are registered on the root and their registrations arrive with the clones. This preserves the DI registrations' own lifetime semantics without running a serializer switch on a clone.

```csharp
var builder = new MicrosoftContainerBuilder();
builder.Registrar.PgSqlTestDatabases()
                 .SystemTextJsonTessagingSerializer()
                 .SystemTextJsonTypermediaSerializer();
await using var host = TestingEndpointHost.Create(
   builder,
   registerTransport: registrar => registrar.NamedPipeEndpointTransport(),
   configureDomainDatabase: TestingEndpointHost.UseDatabasePerEndpointId(PgSqlDomainDatabaseRegistrar.PgSqlDomainDatabase,
                                                                     PgSqlTessagingRegistrar.PgSqlTessagingSqlLayer));
```

A declaration using DocumentDb, TeventStore or snapshots also supplies those features' serializers and SQL layers as appropriate. For HTTP, use `AspNetCoreEndpointTransport()` and call the chosen DI adapter's child-container host integration, e.g. `MicrosoftChildContainerHostIntegration.RegisterWith(builder.Registrar)`. Standalone combined fixtures register the DocumentDb and TeventStore layers they use. Only the exactly-once endpoint composes the Tessaging SQL layer and owns its table set.

For a pure client use the existing `TypermediaClient.Build`, `ConnectAsync`, `Navigator` and `DisposeAsync`. Multiple addresses are multiple calls to `ConnectAsync`. The current test wrapper's extra behavior is choosing a matrix cell. Move that convenience into the suite. The discovery query transport itself requires the type mappings for its wire query, so a client registering only its Typermedia serializer can connect. Add **review-naming: `NamedPipeEndpointTransportRegistrar.NamedPipeEndpointTransportClient(this IComponentRegistrar registrar)`** in `Compze.Tessaging`, returning `IComponentRegistrar`, parallel to the existing public `AspNetCoreEndpointTransportClient`. Today the client-only named-pipe registration is on an internal type. A client can now be composed without server registration, host integration or SQL:

```csharp
await using var client = TypermediaClient.Build(new MicrosoftContainerBuilder(), builder =>
{
   builder.ConfigureTransport(registrar => registrar.NamedPipeEndpointTransportClient());
   builder.SystemTextJsonSerializer();
   builder.DeclareRequiredTypeMappings(registrar => registrar.RequireMappedTypesFromAssemblyContaining<MyTessage>());
});
await client.ConnectAsync(endpoint.Address!);
```

The four named-database declarations use one internal registration method that records their source. A production declaration registers its normal configuration-backed factory and prevents a later pool selection on that builder. SQLite's two public declaration forms share a private method that installs their connection pool. The former provider-specific testing interfaces and the four SQL grants to Hosting.Testing have been removed.

## Packages and readiness

Versions below are estimates against this checkout. The four engines in grouped rows are in the order **MicrosoftSql, MySql, PostgreSql, Sqlite**. The versions express the maturity of each package and the compatibility cost of its change. Release preparation determines final numbers against the versions then shipping.

| Existing package(s) | Estimated version(s) | Dependencies after the split and reason for estimate |
|---|---|---|
| `Compze.DbPool.MicrosoftSql`, `.MySql`, `.PostgreSql`, `.Sqlite` | `0.5.0-alpha`, `0.6.0-alpha`, `0.5.0-alpha`, `0.6.0-alpha` | Existing `Compze.DbPool` and matching `Compze.Sql.<provider>`, plus direct `Compze.Sql.Common` for its internal source. SQLite also directly uses `Microsoft.Data.Sqlite`. A new public operation over established, tested pools. The two SQLite modes share one driver and one package. |
| `Compze.Sql.Common` | `0.10.1-alpha` | Retains Contracts, DependencyInjection, Internals.Logging, Internals.SystemBX and Threading. Internal addition. Add the SQLite DbPool friend beside the other three. |
| `Compze.Sql.MicrosoftSql`, `.MySql`, `.PostgreSql`, `.Sqlite` | `0.9.1-alpha`, `0.9.5-alpha`, `0.8.5-alpha`, `0.10.1-alpha` | Existing Abstractions, Sql.Common and own driver (SqlClient, MySqlConnector, Npgsql, Microsoft.Data.Sqlite respectively). Retain SQL Server's Pkcs pin and SQLite's Threading.Interprocess. Internal routing change. Public production registration and its behavior on a production registrar stay compatible. Remove obsolete grants to Hosting.Testing after migration. |
| `Compze.Hosting.Testing` | `0.6.0-alpha` from `0.5.0-alpha` | Slim to Abstractions and DependencyInjection for the existing `DummyConfigurationParameterProvider` and `CloneAndBuild` extensions. Drops the special registrar, provider references, web framework reference, matrix types and all implicit selection. Breaking alpha change. A pool-only test can remove this reference entirely. |
| `Compze.Tessaging.Hosting.Testing` | `0.11.0-alpha` from `0.10.0-alpha` | Hosting, Tessaging (direct friend), DependencyInjection, Threading and Internals.SystemBX for the host, registry and async lifecycle. Retain direct references required by the retained code, e.g. Underscore for its existing extension. Drops lower Hosting.Testing, Internals.Testing, transport and SQL/serialization implementations. Breaking host/client composition change. |
| `Compze.Tessaging` | `0.18.0-alpha` from `0.17.0-alpha` | Adds the public named-pipe client registration over existing code. Retains its current neutral dependencies (Abstractions, Contracts, DependencyInjection, Internals.Logging, Internals.SystemBX, Tessaging.Abstractions, Threading, TypeIdentifiers, TypeIdentifiers.DependencyInjection, Underscore, Unit and Microsoft.Extensions.Caching.Memory). |

The existing DI, serialization, ASP.NET Core transport, DocumentDb, TeventStore, memory-image state store and interning implementations retain their responsibilities. Each selected SQL feature brings its *own* engine's interner and schema contributions where required. No test package should directly depend on a feature solely to force schema creation. The generic `Compze.xUnitMatrix`, `Compze.Internals.Testing` and `Compze.DbPool` need no API change. `IComponentRegistrar.TryGetTestingRegistrar<T>` is a public DI extension point in its own right; deleting it would be another compatibility decision. (It was deleted on 2026-12-06, with what existed only so a consumer could supply its own registrar.)

**Release cost.** Internal use pins the granting package's version exactly. Allow patch repacks of the four provider variants of DocumentDb, Tessaging, TeventStore, TypeIdentifiers.Interning and MemoryImageStateStore, and the two serializers and ASP.NET Core transport where their grants require it. Budget one patch over the then-current version for each repack with no API change, retaining its direct dependencies and refreshing their versions. Check the release report for the exact closure. Declare each friend dependency directly so the packed nuspec expresses it.

## Compze's matrix belongs to its specifications

Preserve the four columns, spellings and order. The build seeds `src/TestUsingPluggableComponentCombinations` from the example when absent and copies it to test output. `PCTAttribute` supplies the filename to `MatrixTheoryAttribute<SqlLayer, DIContainer, Serializer, Transport>`. Discovery makes a case per configured row. Execution exposes the active `MatrixCombination` through async-local context, including during fixture construction. Before the split the module initializer set `TestEnv.XunitDiscoverer` to an extractor over the four PCT values. The published registrars called through that mutable delegate. [Configuration](../../../TestUsingPluggableComponentCombinations.example) · [PCTAttribute](../../../../test/Compze.Tests.Infrastructure/XUnit/PCTAttribute.cs) · [Current combination](https://github.com/mlidbom/Compze.Utilities/blob/main/src/Compze.xUnitMatrix/MatrixCombination.cs)

Move the four enums, `PluggableComponents`, the dimension-specific `ValueFor` extensions and any `TestEnv` conveniences still used into the locally packed `Compze.Tests.Infrastructure`. Read the active PCT case there directly. Retain the optional extractor for logging outside a matrix case and the module initializer's logging setup. Drop the public setter. The suite's composition takes one cell's values when creating a root, host or client and passes concrete registrations to the published APIs. A running host never has to rediscover its cell on a background task.

| Dimension | What the suite selects |
|---|---|
| `MsSql / MySql / PgSql / Sqlite / SqliteMemory` | The corresponding test-database method. In combined storage specs, use the same choice for the production domain database, DocumentDb, Tessaging and TeventStore registrations. Both SQLite modes use the same persistence registrars. A standalone storage container omits Tessaging persistence. |
| `Microsoft / Autofac` | The existing concrete container builder and its matching `*ChildContainerHostIntegration.RegisterWith` wherever the host needs it. A plain DI-only case can still build an empty container. |
| `SystemTextJson / Newtonsoft` | The corresponding existing registrations for Tessaging, Typermedia, DocumentDb, TeventStore and taggregate snapshots. The broad suite fixture installs that set **once on the root** when previously supplied through pool setup or an explicit serializer request. A pure client uses only its Typermedia serializer. `PCTSerializerAttribute` continues enumerating both serializers independently, with no four-column context. |
| `AspNetCore / NamedPipes` | Use endpoint registration for servers and the client-only registration for pure clients. Preserve the current standalone client's JSON configuration registration if a fixture relies on it, using its container builder before `TypermediaClient.Build`. |

Leave combined-feature composition in `Compze.Tests.Common` where it is already used. Put the matrix methods needed by lower-level tests and the AccountManagement sample tests in `Compze.Tests.Infrastructure` so referencing them introduces no cycle. Provider references point **from** these test sprojs to the leaves. Preserve the same-machine child executable's explicit serializer argument across the process boundary. Preserve the example's two SQLite-memory/Microsoft/System.Text.Json rows and the three rows in `.github-ci`. Actual Linux CI generates every SQL × DI × transport combination with System.Text.Json and the SQLite-memory subset with Newtonsoft. Windows repeats the SQLite modes with System.Text.Json. [CI matrix](../../../../.github/workflows/ci.yml) · [CI configuration file](../../../TestUsingPluggableComponentCombinations.github-ci)

The matrix adapters now live in `test/Compze.Tests.Infrastructure/Matrix`, referenced by the lower specifications as well as the combined suites. The combined fixture in `Compze.Tests.Common` still decides which features it needs. Matrix host and pure-client factories capture the row at construction. The suite returns a real `TypermediaClient`.

## Upgrade at the three consumers

| Checkout inspected | What changes for the consumer |
|---|---|
| Tooling, then in `~/.claude`, now Cloyt (mlidbom/Cloyt), which has its history | Main at `eadbd0dc7` did not contain the pooling change. The concrete case is `the-specifications-on-dbpool` at `cbdc5844d`, in `src/ClaudeTooling.RunningSessions.InTheSpecifications/RootContainerOfTheHubs.cs`. Replace `new MicrosoftContainerBuilder(new TestingComponentRegistrar())` and `DbPool(HowLongAReservationLasts).PgSqlDbPoolSqlLayer()` with the first two statements of the PostgreSQL example, retaining the existing 30-minute constant. Drop the `Compze.Hosting.Testing` reference and using, retain the PostgreSQL pool and Microsoft DI. Retain the preflight, server setting, per-sandbox root and hub clone/disposal sequence. The production hub can continue to declare its named domain database, named pipes and Newtonsoft. Inspect `src/Directory.Packages.props` for old transitive pins for unrelated providers and remove the ones the resulting graph no longer uses. The branch's existing restore assets show both SqlClient 6.1.3 and Pkcs 11.0.0. |
| JAStudio, `C:\Dev\JAStudio`, main `e78625df0` | No direct reference to either testing package or use of the registrar found. `JAStudio.Core.Specifications.csproj` uses Microsoft DI and its host integration. Its reservoir specifications use `Microsoft.Data.Sqlite` directly. Its current test assets likewise lack the two hosting-testing packages. No call-site migration and no reason to introduce DbPool for these files. If JAStudio later elects pooled named SQLite databases, the existing `Compze.DbPool.Sqlite` package is the opt-in. |
| Deskmancer, `C:\Dev\Deskmancer`, main `5fc2ebc7` | No hosting-testing package or registrar use found. `ApplicationBootstrapper` uses its own `DeskmancerComponentRegistrar`, Microsoft DI and production wiring. `ObservationChannelEnvironment` declares named pipes and Newtonsoft for its best-effort endpoints. `SettingsMatrixAttribute` drives its own animations matrix via `Compze.xUnitMatrix`. Leave all three unchanged. Pkcs also has an independent use in Deskmancer's update verification. Its presence there is no evidence SQL Server still arrives through Compze. |

For a coordinated consumer upgrade, upgrade that fproj's Compze packages as the skill `upgrading-compze-packages` says, then build and run that consumer's specifications. Check the specific sproj's restored assets after removing obsolete pins. Cloyt's PostgreSQL-only graph should lose the SQL Server → Pkcs path even if some *other* application legitimately uses Pkcs. A consumer commit referencing pending versions waits for those versions on nuget.org before pushing.

For other consumers, the existing all-provider versions remain available. Publish a breaking-change entry mapping `new TestingComponentRegistrar()` and `CurrentTestsDbPoolIfNotCloneContainer()` to explicit root selection, `CurrentTestsConfiguredSqlLayer(name)` to the chosen feature registrations, `CurrentTestsSerializersIfNotClonedContainer()` and the transport selectors to their production counterparts, and `DIContainer.CreateTestingContainerBuilder()` to the chosen builder and host integration. The two old host factories migrate to the overload with matching ownership. `TypermediaTestClient` callers move to the pure client. Consumers running their own matrix can continue using `Compze.xUnitMatrix` with their own dimensions and composition.

## Implementation increments and verification

Each numbered increment ends with a build and **`C-Test -All`**. Support the old public entry points until their callers have moved. Sync changed references with `C-FlexRef-Sync` at the repository root. This plan needs no new sproj. If a separate package-fixture sproj is warranted during implementation, create it with `C-Create-Project` and sync it too.

1. **Make pooled named databases explicit.** Introduce the internal source and the five opt-ins in the existing SQL/DbPool packages. During the transition the old testing registrar still works on its original path. Specify the new behavior through an ordinary builder: a production declaration writes and reads pooled data, sibling clones see the same reservation, a second name is isolated, mixing providers fails, and disposal returns reservations. Cover SQLite's two modes, auxiliary names and explicit file path. Retain existing reservation-length tests and a 30-minute caller case. The first increment alone gives Cloyt a migration path.
2. **Make endpoint composition explicit.** Add both host overloads beside the old factories, the endpoint-id database binding and the client-only pipe registration. Exercise actual sends, pure-client navigation, best-effort startup without SQL, durable delivery across a host restart on a borrowed root, and owned-root cleanup. Retain the registry and background-failure specifications. Exercise both transports and serializers. No new specification needs an internals grant.
3. **Move suite composition.** Add fixture-local switches over the existing PCT dimensions, referencing the implementations they choose. Move Compze and AccountManagement call sites over while the old APIs still compile. Migrate the serializer-only cases, standalone storage and performance fixtures as well as endpoint and client fixtures. Run the full suite and the existing CI matrix. Check that the selected row still appears in discovery and failures.
4. **Cut the old edges and pack.** Move the matrix types fully to the test side, remove the old selectors, overrides and test client wrapper, shrink the two published testing sprojs, remove the old SQL friend grants and sync. Update package READMEs and changelogs. Run the suite again. Pack, then restore and run a minimal external-style fixture using **PackageReference** with an isolated package cache and the candidate feed. Inspect the nuspecs, `project.assets.json` and framework references. Exercise the PostgreSQL example without any ambient test configuration. It must restore Npgsql and the selected DI adapter, and omit SqlClient, MySqlConnector, Microsoft.Data.Sqlite, the other three DI adapters, both Compze serializers, Tessaging transports and the ASP.NET Core framework. Repeat for each engine and both SQLite modes; an HTTP host should acquire its chosen host integration, and a named-pipe-only host should work without ASP.NET Core. This proves the published boundary that the all-sprojs solution cannot prove.

## Observed package boundary

On threadripper, a fresh NuGet cache and the candidate feed supplied eight external `PackageReference` consumers. The utilities package, each of the five pool selections and both host transports restored, built and ran. The PostgreSQL consumer restored Npgsql and Microsoft DI. Its assets excluded SqlClient, Pkcs, MySqlConnector, SQLite, the other DI adapters and both Compze serializers. The named-pipe host and pure client connected with no ASP.NET Core framework reference. The HTTP pair connected with that framework and the Microsoft child-container host integration.

The permanent `TestingPackageDependenciesPolicy` follows NuGet's restored edges, including framework references, from each hosting-testing package. A concrete provider fails the policy with its dependency path. Each DbPool provider is also checked for paths to another SQL engine.

## Alternatives and scope

- **A thin hosting core and four new hosting provider packages** would preserve the current override mechanism. Each would wrap a DbPool package that already depends on the matching SQL package and is already for tests. The direct registration costs a change to the four SQL registrars but gives existing DbPool consumers the behavior in the package they already select, including consumers with their own registrar.
- **Retain a parameterless factory on a published all-provider compatibility package.** It would give a shorter upgrade to callers who want Compze's particular matrix, while preserving the original dependency problem for anyone following the existing quick start. Prefer explicit composition and the earlier package version for consumers deferring migration. A runtime switch, assembly scanning, or marking drivers private cannot make a consumer's restore graph correspond to a source-code choice.
- **A package per combination, or four more DI testing wrappers.** Neither owns new behavior. DI adapters already accept normal registrars. Serializers and transport registrations also have independent owners. Leave named pipes within Tessaging while it adds no external transport dependency. Splitting every feature serializer into further assemblies and changing the CI matrix are separate decisions.
- **Replace the configuration service in tests.** `IConfigurationParameterProvider` serves settings unrelated to databases. A pool should only handle requests for named domain databases. Maintaining that boundary also preserves SQLite's explicit-file semantics.
