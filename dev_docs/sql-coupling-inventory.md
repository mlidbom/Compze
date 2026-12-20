# Compze.Sql in an fproj of its own: what couples it to Compze

> **Done, 2026-12-19:** the SQL plumbing, the domain database declarations, their testing packages and Compze.Internals.Logging
> are the fproj Compze.Infrastructure, [mlidbom/Compze.Infrastructure](https://github.com/mlidbom/Compze.Infrastructure), named Compze.Internals until its
> rename that evening.
> Compze takes SQL at `CompzeInternalsSqlVersion` and Logging at `CompzeInternalsLoggingVersion`.
> Both started at 0.75.0-alpha, the last release Compze made of them. This document records the move.
>
> **Since the move**, the interning backends register the interner on the domain database themselves.
> Compze.Internals.Sql has no dependency on Compze.TypeIdentifiers. The references to copies of SQL and
> registration in Compze.Sql below describe the original extraction.

**What Compze.Sql uses of Compze is small; what Compze uses of Compze.Sql is the problem.** Compze.Sql needs 27 public
members of three Compze sprojs, all of which copies or small moves can replace, except one process-wide registry it shares
with the memory image state store. Compze's 12 SQL feature backends reach into Compze.Sql through InternalsVisibleTo
grants: 77 internal members of 35 types, which would have to become a designed, published API. Compze.Sql changed together
with the features that use it about once a day in December 2026, which says more about today's boundary than about the one a
move would draw: see "What it costs".

Asked on topic
[Extracting Compze.Sql to its own fproj](cloyt:topic?id=31d2330f652746688e33a3ff8375e053), investigated in pow
[extracting-compze-sql](pow:688df72c354d40aab07b2efd5476aa24). A move would follow
[the library extraction plan](strategic/library-extraction-plan.md), whose "What stays in Compze" lists Compze's SQL
plumbing today: "they serve Compze's frameworks, and change with them". The type identifiers' interner left Compze on
copies of Compze.Sql, `Compze.TypeIdentifiers.Sql.*`, rather than wait for this: see
[the type identifiers' coupling inventory](type-identifiers-coupling-inventory.md).

Magnus's decisions, each on a topic of its own, 2026-12-19:

- **It moves.** Topic [Move Compze.Sql out now, or keep it in Compze?](cloyt:topic?id=a1f64d4566d448f6b6b91e16204b414f),
  and on the log lines' topic: "A bit of questionable API decisions I can live with in exchange for one more significant
  piece of complexity out of the repo I want to concentrate on teventive and tessaging. Getting Sql out is also required for
  any significant further splitting".
- **What it is for:** public, but "specifically for implementing storage for Compze components": "It is not truly a general
  use thing, it is for building the next thing usable by compze, or to enable moving out the tevent store, memory image
  store, document db etc". Its README says so. So the members the backends use are published largely as they are, with
  `review-naming:` on doubtful names, rather than redesigned first.
- **The durable-resource registry is dropped:** topic
  [Compze.Sql blocker: where the durable-resource registry lives](cloyt:topic?id=879420b864a944ef866a51959d33be69).
- **Its log lines stay, through one static setting in Compze.Sql** that Compze's SQL backends point at Compze's log as they
  register: topic [Compze.Sql blocker: its warnings of slow database calls](cloyt:topic?id=2c1204c84d2c4e319e52ccfe7976354c).
- **Connection strings by name come from .NET's `IConfiguration`,** and Compze's `IConfigurationParameterProvider` is gone:
  topic [Compze.Sql blocker: the configuration interface only it reads](cloyt:topic?id=707703987f924900b78a5d699a96a8bc).
  Done in `c9170d6f2`.
- **Internals means "for building Compze components", so Compze.Sql splits:** its building blocks are
  `Compze.Internals.Sql.*` again, and thin `Compze.Sql.MicrosoftSql`, `.MySql` and `.PostgreSql` retain the domain database
  declarations that applications call. Topic [The meaning of Compze.Internals](cloyt:topic?id=8271c264b5fc4a2c81b6fd0a7743e072):
  "It is not that it is unstable, or that it has only internal types. It means that the libraries are intented for building
  compze components", and "a disclaimer, not a prohibition".
- **The new fproj is Compze.Internals,** and Compze.Internals.Logging moves into it after Compze.Sql, so that Compze.Sql writes
  through Compze's logger again and the `SqlWarnings` seam goes: topic
  [Compze.Internals is the new fproj](cloyt:topic?id=031beb28ecbd44209e430d48c849868e).

## Where the move stands, 2026-12-19

**Compze.Sql uses nothing of Compze's but its own sprojs and other fprojs' packages, and Compze's backends use only its public
API.** What is left is the move itself: the repository, a last release of the packages from Compze, the export and the switch
to packages; then Compze.Internals.Logging. All on branch `extracting-compze-sql`:

- **Configuration,** `c9170d6f2`: the declarations by a connection string's name read .NET's `IConfiguration`;
  `IConfigurationParameterProvider` is gone.
- **The durable-resource registry,** `47f91629f`: dropped. The memory image state store's files catch .NET's rejection and
  name their folder and `AllowNonAtomicCommitsWithDatabase()` themselves.
- **Warnings,** `7494debea`, then restored: Compze.Sql wrote through a static `SqlWarnings.WriteTo` seam, which each of the
  12 backends pointed at Compze's log, while Compze.Internals.Logging was to stay in Compze. Once Logging was to move with
  it, it writes through `CompzeLogger` again and the seam is gone, on Magnus's go on topic
  [Compze.Internals.Sql writes its warnings through CompzeLogger again](cloyt:topic?id=3eb7b83ad7cd420d98db5bbc3dc9245c).
- **Logging,** `0b183107a`: Compze.Internals.Logging uses nothing of Compze's but the utilities' packages: a private copy of
  `StringIndenter.IndentToDepth`, its one use of Compze.Internals.SystemBX, on topic
  [Cutting Logging loose: its one use of Compze.Internals.SystemBX](cloyt:topic?id=599695df28f64f97820225fec311e66c).
- **SystemBX,** `28ee34d7c`: Compze.Sql has copies of the helpers it used, under `Compze.Internals.Sql.Common._private.SystemBX`, and
  calls Compze.SystemBX's `ToUniversalTimeRequiringKind()` since main moved `ToUniversalTimeSafely` there;
  `IThrowOnReentrancyAsyncLock`, which only it used, moved into it with its specifications.
- **The backends' API,** `d726eaf77`, `b53ae1262`, `1416c6536`: the 35 types are public, in namespaces by what they hold,
  `.Connections`, `.Commands`, `.Schema`, `.ProcessLocks`, `.TestPools` and `.Wiring`; the plumbing members stay internal;
  members nothing used were removed rather than published; the grants to the backends are gone.
- **READMEs,** `e1e439a65`: for implementing storage for Compze components.
- **The split,** `054636f22`, `25a6c306e`: `Compze.Internals.Sql.Common`, `.MicrosoftSql`, `.MySql` and `.PostgreSql`, with
  their namespaces; thin `Compze.Sql.*` with the declarations, in `Compze.Sql.<engine>.Wiring` as before, so that
  applications such as Cloyt can use their existing code. Compze.Sql.Common is retired, in `RetiredNuGetPackageIds.txt`.
- **Specifications,** `d0c059289`: Compze.Sql.InternalSpecifications runs on Compze.Sql's own testing packages, DbPool, DI
  and xUnit, with test infrastructure of its own, copied where Compze's had what it needed.

Checked: the build has no warnings; the code policies and Compze.Sql's specifications pass locally on the three servers.
Locally during the work, Compze.Tests.Integration and the Tessaging specifications passed on the three servers, but for one
memory image specification that flakes under load, on topic
[Flaky: a memory image disposed while its unit of work commits, under load](cloyt:topic?id=f7a0c49a25a14f99a277d30869ae73f0).
CI run 50510635085, over TCP on Linux, all three servers and the Release build, passed on `1416c6536`.

What still couples the two, and stays:

- **Compze's specifications follow Compze.Sql's commands** through the `DiagnosticListener` named `Compze.Sql.Specifications`,
  whose `CommandTextAssigned` event `Compze.Internals.Sql.Common.Commands.DbCommandBX.SetCommandText` writes with the command:
  Compze.Tests.Infrastructure's `ServerDatabaseCommandBlocker`, `InjectedDatabaseCommandFailure` and
  `Sql.DatabaseCommandConnectionCapture`. Across fprojs, renaming the listener or the event, or writing something else, breaks them
  at their next take of Compze.Sql's packages. `DbCommandBX`'s documentation of the listener says so.
- **Black-box specifications of the backends' API** exist only as Compze's integration tests: see "Specifications" below.
  They don't block the move: the interner and DI moved with their own specifications only, and Compze's suite runs over
  every release of Compze.Sql that Compze takes.

Terms used here:

- **Compze.Sql:** the eight sprojs named `Compze.Sql.*` under `src`, and Compze.Sql.InternalSpecifications.
- **The backends:** the 12 sprojs that store Compze's features in SQL: Compze.DocumentDb, Compze.Tessaging,
  Compze.Teventive.TeventStore and Compze.Teventive.MemoryImageStateStore, each `.MicrosoftSql`, `.MySql` and `.PostgreSql`.

Measured at `1bd0650dc` (2026-12-19): the uses with `C-Get-AssemblyUses` over a Debug build, in both directions; the
project files; the commits with `git log`. No tests were run for this.

## What Compze.Sql is

| Sproj | Lines of C# | Public types |
|---|---|---|
| Compze.Sql.Common | 2,172 | None: all `_internal` or `_private`, granted to 17 sprojs |
| Compze.Sql.MicrosoftSql, .MySql, .PostgreSql | 580–807 each | `MsSqlDomainDatabaseRegistrar` and its counterparts: an endpoint's domain database, declared |
| Compze.Sql.Testing | 129 | `TestDatabaseSchemas` |
| Compze.Sql.MicrosoftSql.Testing, .MySql.Testing, .PostgreSql.Testing | 60 each | `MsSqlTestDatabasesRegistrar` and its counterparts: test databases from a DbPool |
| Compze.Sql.InternalSpecifications | 1,167 | |

Its public face is seven types. Everything else is shared with the backends through InternalsVisibleTo:

- **Connections joined to the ambient transaction:** one connection per transaction, whose commit is the transaction's
  decision (`DatabaseTransactionAsTheDecision`), never escalated to a distributed transaction.
- **Commands:** `UseConnection`, `UseCommand`, `ReadRows`, prepared statements and typed parameters, and which driver
  exceptions are deadlocks and key violations.
- **The schema:** each backend's tables, contributed to one schema-creation batch, run once under an application lock.
- **Database process locks:** a lock table with holders and handover requests, for Tessaging and the memory image state store.
- **Test databases:** a DbPool's databases, given to a root container's named domain databases.
- **The type-id interner's database:** `MsSqlTypeIdInternerOnTheDomainDatabase()` and its counterparts supply the interner
  of the Compze.TypeIdentifiers fproj with its database.

## What Compze.Sql uses of Compze

All public. Its other dependencies are other fprojs' packages: Compze.Utilities' Contracts and Threading, Compze.DependencyInjection,
Compze.DbPool and Compze.TypeIdentifiers.Interning's SQL layers.

| Sproj used | What | What a move takes |
|---|---|---|
| Compze.Internals.Logging | 13 members: `CompzeLogger.For`, `ILogger.Info` and `ILogger.Warning`, in `LongDatabaseWaits.cs` (slow statements and opens), `DatabaseProcessLockSession.cs` (a lock's session ended before its release) and `DbCommandBX.LogCommand` | Drop the log lines, as the interner's copies did, or a seam: see below |
| Compze.Internals.SystemBX | 11 members: `EnumerableBX.ForEach`, `IThrowOnReentrancyAsyncLock`, `TransactionScopeBX.Execute` and `SuppressAmbientAsync`, `TransactionBX.NoTransactionEscalationScope` and `OnCompleted`, `DateTimeBX.ToUniversalTimeRequiringKind` | Copies, as DI's and the interner's took |
| | `DurableResourcesOfTransactions.TakesPart` and `DurableResource.ThatCanShareItsTransaction` | **Not a copy:** see below |
| Compze.Abstractions | `IConfigurationParameterProvider.GetString`, in the three `…DomainDatabase(connectionStringName)` overloads | The interface moves with its only reader, or .NET's configuration takes its place: see below |

### The durable-resource registry can't be copied

`Compze.Internals.SystemBX.TransactionsBX.DurableResourcesOfTransactions` is one static, process-wide record of the durable
resources in each transaction. Compze.Sql's connection pool records each connection there; the memory image state store
records its files there, as a resource that rejects sharing its transaction
(`Compze.Teventive.MemoryImageStateStore._private.Files.DurableFileParticipant`). So a unit of work that writes both is
rejected with a message that names the store's folder, the database connection, and
`TaggregateFilesBuilder.AllowNonAtomicCommitsWithDatabase`, the declaration that allows it.

A copy in Compze.Sql would split the record in two. The unit of work would still be rejected, in either order: both take
part as durable participants, and .NET rejects a second one rather than make the transaction distributed. But the rejection
would be .NET's own, "Implicit distributed transactions have not been enabled", or Compze.Sql's
`DurableResourceAlreadyInTheTransactionException`, neither naming the files or the declaration; the specifications in
`Given_a_tevent_store_and_a_memory_image_state_store_stored_in_files.cs` would fail.

**Decided: the registry is dropped.** Magnus, on its topic, 2026-12-19: "The only thing it adds is a better error? If so I
say we drop it for now. Not worth an fproj". The files can still name themselves and the opt-out when they take part
second, by catching .NET's rejection, as Compze.Sql's connections do with `DurableResourceAlreadyInTheTransactionException`.

### The logger can't be copied either

`Compze.Internals.Logging.CompzeLogger.Backend` is set once per process, by the host, such as to Serilog. A copy's lines
would go to the copy's default, standard error, not to Compze's log. So Compze.Sql's log lines are dropped, or written
through a seam that Compze connects to its log. They are the warnings of `LongDatabaseWaits`, of a database call of two
seconds or more, which the `diagnosing-ci-flakiness` skill reads, and the warning of a lock whose session ended before its
release. `DbCommandBX.LogCommand` has no callers.

### The configuration interface has no other reader

`Compze.Abstractions.Configuration.IConfigurationParameterProvider` is read in Compze's libraries only by Compze.Sql's three
declarations by a connection string's name. Compze.Hosting.Testing registers a provider that throws, for tests whose
components must never read configuration, and some of Compze's tests register providers of their own.

## What Compze uses of Compze.Sql

Of its public API: the domain database declarations and the test databases, by Compze.Tests.Infrastructure, the integration
and performance tests, the samples and the website. Packages serve those as they are.

Of its internals: each backend uses 14 to 37 internal members, 77 of 35 types in all:

| What | Used by |
|---|---|
| `IDbConnectionPool`, 9 members, `ICompzeDbConnection`, 3, each engine's pool and connection type | All 12 |
| `DbCommandBX`, 6 members; each engine's parameter extensions, 5; `SqlExceptions.IsDeadlockVictim` and `IsPrimaryKeyViolation`; `SqlCommandBX.ExecuteCancellableScalarAsync` | All 12; the last by SQL Server's Tessaging |
| Each engine's schema contribution registrar, and `…SqlLayerSchemaManager.EnsureSchemaInitialized` | All 12 |
| `IDatabaseProcessLocks`, 9 members, `HandoverTakeOutcome`, `IDatabaseProcessLockHold`, and each engine's registrar | Tessaging and the memory image state store |
| `IMsSqlConnectionPool.CreateDedicatedPool` and its counterparts | The memory image state store |
| Each engine's `…TypeIdInternerOnTheDomainDatabase()` | DocumentDb, Tessaging and the tevent store |
| `PooledDomainDatabase.GetOrAssignEndpointNumber` | Tessaging, which numbers its tables per endpoint in a test pool |

A grant across fprojs makes every change to those internals a breaking release for Compze, which then has to take Compze.Sql
at exact versions. So the ways out are:

- **A designed public API for the backends.** Published, as Compze.Internals.* are, for Compze's own use, with an API free
  to change at any release. What it takes: choosing what of the 35 types to publish, naming and documenting them as a
  public surface, and specifying it.
- **The backends move with Compze.Sql.** No: they use their own frameworks' internals as deeply. The SQL Server ones, for
  example: Compze.Tessaging.MicrosoftSql 60 internal members of Compze.Tessaging, Compze.Teventive.TeventStore.MicrosoftSql
  30 of Compze.Teventive.TeventStore.Abstractions, Compze.DocumentDb.MicrosoftSql 17 of Compze.DocumentDb,
  Compze.Teventive.MemoryImageStateStore.MicrosoftSql 9 of Compze.Teventive.MemoryImageStateStore.

### What in Compze.Sql is Compze's own wiring

- **The interner's database:** the three `…TypeIdInternerOnTheDomainDatabaseRegistrar` and `…DomainDatabaseOfTheTypeIdInterner`
  make Compze.Sql depend on the type identifiers' fproj. That is no cycle while the interner runs on its own copies; if it
  is ever to run on Compze.Sql's packages, this wiring moves into Compze first.
- **Endpoints:** `GetOrAssignEndpointNumber`, and the declarations' documentation, speak of Compze's endpoints.

## Specifications

- **Compze.Sql.InternalSpecifications** tested the internals on Compze.Tests.Infrastructure's matrix (`TestEnv.SqlLayer`,
  `MatrixDbPoolRegistrations.RegisterMatrixDbPoolIfNeeded`) and Compze.Internals.Testing. Since `d0c059289` it runs on Compze.Sql's testing
  packages and DbPool directly, as the interner's specifications have since `0bc490135`. While it lives in Compze's
  repository, its `EachSqlLayerTheoryAttribute` reads Compze's combinations file. `EveryThreadPoolThreadHeldNamespacePolicy`
  counts its copy of `EveryThreadPoolThreadHeld`.
- **Much of what Compze.Sql promises is specified only through Compze's integration tests:** among others
  `WithOneConnectionPerDatabase`, `WithEveryThreadPoolThreadHeld`, `ProductionSchemaCreation` and the memory image state
  store's and endpoint handover's tests in Compze.Tests.Integration. They stay in Compze. A release of Compze.Sql would be
  verified by its own suite only, so that suite needs black-box specifications of the public API above first.
- **Code policies:** `CodePolicies.DirectReaderExecutionPolicy` and `NpgsqlCommandExecuteReaderPolicy` hold the backends
  and Compze.Sql to one place that executes readers; `TestingPackageDependenciesPolicy` names `Compze.Sql.` packages. Each
  fproj would police its own side.

## Outside the code

As for the earlier moves: FlexRef's properties, the `.slnx` files, the version in `CompzePackagesFromOtherRepositories.props`,
a repository with build, CI with the three database servers, publishing and the shared catalog.

## What it costs: changes that span both

121 commits changed Compze.Sql's C# in November and December 2026 (the repository has none in October): 31 in November, 90 to 2026-12-19.

- **35 changed only Compze.Sql.**
- **21 were repository-wide sweeps or takes of other fprojs' packages,** which each fproj makes by itself: the BX renames,
  SystemCE's split, `caf()`, ordinal comparisons, new Threading and DbPool releases, the type identifiers' move.
- **14 changed Compze.Sql together with Compze's tests only.**
- **51 changed Compze.Sql together with other library code:** 30 with Compze's frameworks, Tessaging, the tevent store, the
  memory image state store, DocumentDb or Hosting, 10 in November and 20 in December; the others with DbPool before it
  moved, the interner, or Threading. Among them: cancellation through every database wait, process locks for endpoint
  handover, fencing the memory image's writes, schema lending to test pools, opening connections through a source.

What the 30 were: 5 were SQLite's, which is gone now; 3 were one-offs, SQLite's removal and the interner's move. The other 22
each gave Compze.Sql something a feature needed: cancellation, asynchronous calls, a database commit as the transaction's
decision, process locks for endpoint handover and the memory image state store, and the test pools' schemas. In an fproj of
its own, each of the 22 would have been a release of Compze.Sql before Compze could take it, the cost DbPool's, DI's and the
type identifiers' moves accepted.

**The count measures today's boundary, not the one a move draws.** Magnus, on topic
[Move Compze.Sql out now, or keep it in Compze?](cloyt:topic?id=a1f64d4566d448f6b6b91e16204b414f), 2026-12-19, on a first
recommendation to wait for these changes to slow: "That's circular thinking IMO. The entaglements stay because it is in the
fproj and it stays in the fproj because of the entaglements". While Compze's internals cost nothing to use, features put
whatever they need into Compze.Sql; a published API is what makes both sides settle.

## What would need to change

1. **In Compze, before the move:** done, as "Where the move stands" says, but for black-box specifications of the backends'
   API, which can follow in the new fproj.
   - ~~A home for `DurableResourcesOfTransactions` that both Compze.Sql and the memory image state store reach.~~ Dropped.
   - ~~Copies of the 12 other SystemBX members; the log lines dropped or given a seam; the declaration by a connection
     string's name retained in Compze, or `IConfigurationParameterProvider` moved upstream.~~ Copies; `CompzeLogger`, with Logging moving too; `IConfiguration`.
   - ~~The 77 internal members the backends use made a public API, named and documented as one, and the InternalsVisibleTo
     grants to the backends removed.~~
   - Black-box specifications of that API, on DbPool directly, in place of what Compze's integration tests cover today.
2. **`C-Export-ProjectsWithHistory`** of the eight sprojs and the specifications.
3. **The new repository:** build, CI with the three database servers, publishing, catalog, code policies; its first release.
4. **`C-Replace-ProjectsWithPackages` in Compze,** with the version in `CompzePackagesFromOtherRepositories.props`.
