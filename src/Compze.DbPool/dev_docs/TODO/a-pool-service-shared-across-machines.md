# One DbPool service for a network

**Design proposal, 3 December 2026.** A test on either machine asks one Tessaging endpoint for an empty
PostgreSQL, MySQL or SQL Server database. The test then connects directly to that database. The service owns
reservations and resets for every SQL instance it manages. The SQL instance itself admits only one owner.
Both SQLite providers keep working locally, including when the network service is down.

Magnus chose one endpoint for the LAN and, for the first release, at most one instance of each server type.
For example, the service on threadripper could manage PostgreSQL on workstation and MySQL and SQL Server on
threadripper. Its configuration may contain zero, one, two or three instances. The eventual goal is any number.
Routing among instances of the same type and how an administrator expresses that choice are deferred.

## What changes for a test

A PostgreSQL test using named domain databases **today**:

```csharp
var builder = new MicrosoftContainerBuilder();
builder.Registrar.PgSqlTestDatabases().PgSqlDomainDatabase("Orders");
using var root = builder.Build();
```

**With the service**, the same three lines still declare the database. The test environment supplies one DbPool
service address. The provider package selects PostgreSQL. The root owns the reservations and its clones share
them, so restarting an endpoint on that root reopens its data. Disposing the root returns all its databases.

A consumer asking for a connection string directly **today**:

```csharp
var builder = new MicrosoftContainerBuilder();
builder.Registrar.DbPool(TimeSpan.FromMinutes(5)).PgSqlDbPoolSqlLayer();
using var root = builder.Build();

var pool = root.Resolve<DbPool>();
var connectionString = pool.ConnectionStringFor("Orders", cancellationToken);
```

**Proposed direct use** in a test root:

```csharp
var builder = new MicrosoftContainerBuilder();
builder.Registrar.PgSqlTestDatabases(TimeSpan.FromMinutes(5));
using var root = builder.Build();

var pool = root.Resolve<DbPool>();
var connectionString = pool.ConnectionStringFor("Orders", cancellationToken);
```

The example opts the root into supplying named domain databases too. Preserve the existing direct-only
registration for callers that also declare databases from application configuration. The registration can
select a remote provider internally. Neither registration may turn a failed reservation into a connection
to the configured production database. SQLite disk and memory retain their current registration, connection
strings, file cleanup and keep-alive connection. They need no service installation or service setting.

A database is empty when first handed to a test. Concurrent calls for the same reservation name in one pool
get the same prepared database. Other names can proceed independently. A later call for a live reservation is
a local lookup. There is no DbPool call to open an ADO.NET connection or to execute SQL.

## Installation, configuration and discovery

A release makes the service available. The machine administrator decides when to install or upgrade it.
Ship a self-contained executable. On Windows, ship an MSI that installs and registers the Windows service,
enables automatic startup and starts it. Offer the MSI directly and through WinGet. On Linux, propose a
distribution package with a systemd unit. Run the same executable in the foreground for a disposable CI job.
A .NET tool would distribute an executable through NuGet but leave machine service installation to another
component. The public installer should do that work. [Windows service installers](https://learn.microsoft.com/en-us/dotnet/core/extensions/windows-service-with-installer)
and [WinGet packages](https://learn.microsoft.com/en-us/windows/package-manager/winget/).

**Installation finishes with zero SQL instances configured.** Install a sample and an empty, access-controlled
configuration file in the machine's application data directory. Afterwards the administrator edits the file,
enters the reachable SQL addresses and connection strings, and restarts the service. Use this same procedure
to reconfigure. Read the file at startup and report each provider's readiness. A Blazor administration app
can eventually use the Tessaging endpoint. A file watcher and an administration UI can both wait.

An upgrade preserves the file and live reservations. Removing or replacing an instance requires draining its
reservations or letting them expire before retiring its databases. A grant is bound to the SQL instance that
issued it; it cannot be redirected by a configuration edit. On reattaching an instance the service reconciles
its catalogue. Uninstall removes the service. Deleting databases is a separate administrative action.

The test process receives one address. On the TCP branch, an endpoint binds an OS-assigned port and
`TypermediaClient.ConnectAsync` takes an `EndpointAddress`. Host `EndpointRegistryServer` inside the DbPool
process at its configured discovery address. The service announces only its own endpoint in the DbPool
registry. A client opens `NetworkEndpointRegistry`, finds that address and connects as a pure client. Reuse
the connection across test roots in a process. After a restart, resolve the new endpoint address under the
caller's deadline. An advertisement only says where to connect. It grants no database reservation or ownership.
The service starts without borrowing a database from itself. [TCP branch design and lab results](https://github.com/mlidbom/Compze/blob/6651f7fa1123cd403a258612847bc13cfe0159e7/src/Compze.Tessaging/dev_docs/TODO/tcp-transport-and-discovery-across-machines.md)

The branch's TCP transport and registry currently authenticate nobody and carry traffic in the clear.
A SQL connection string can carry a password. For public use on a shared network, setup must support an
authenticated, encrypted channel from the client to the configured service and authorized access to its
reservations. The branch as it stands is suitable for trials on an isolated network. Keep the service's
administration credential on the service machine. Return only client-reachable SQL addresses and credentials
that grant the test the rights it needs in the borrowed database. Account for integrated SQL Server
authentication under the caller's identity. Exercise the consumer's actual schema, locking and transaction
operations with these rights. Exclude credentials from advertisements, logs and exception text.

## What the SQL server owns

The service opens one dedicated, unpooled SQL connection per configured instance. Take the same exclusive
lock for every service version and for every alias of that instance, before accepting work on it. If the
attempt fails, report that provider unavailable with its reason. Healthy providers keep serving.

| Provider | Where the service takes the ownership lock |
| --- | --- |
| PostgreSQL | One fixed advisory lock key in the `postgres` maintenance database, held by the connection. [PostgreSQL advisory locks](https://www.postgresql.org/docs/current/explicit-locking.html#ADVISORY-LOCKS) |
| Microsoft SQL Server | `sp_getapplock` in `master`, with a fixed resource and database principal, exclusive mode and connection ownership (`Session`). [SQL Server application locks](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql) |
| MySQL | One fixed `GET_LOCK` key on the server, held by the connection. [MySQL locking functions](https://dev.mysql.com/doc/refman/8.4/en/locking-functions.html) |

A DbPool catalogue on each instance records the physical databases the service creates, which are ready or
being prepared, and each grant, return and expiry. Commit the decision before replying.
Serialize the short catalogue transitions through the physical connection holding the lock, with automatic
reconnection disabled. A process that loses that connection cannot grant from memory. It reacquires the lock
and reads the catalogue before serving the provider again. PostgreSQL's catalogue lives in a dedicated schema
of the same maintenance database as the lock. SQL Server and MySQL can address a separate administration
database on the instance from the connection holding the lock.

Preparation records its physical database and operation identity before dispatching SQL to a worker connection.
Only the owner can publish it as ready after that worker finishes. Other databases keep serving during slow DDL.
If ownership changes during preparation or the outcome of DDL is unknown, retire that physical database identity.
A replacement allocates a different physical name. A late worker can then touch only the database that was
retired. Recovery honors every committed live reservation, even one whose reply was lost. Where the catalogue
is unreadable, stop allocating on that instance. A damaged or missing catalogue alongside existing databases
requires recovery before any automatic drop. DbPool 0.7.0 already makes an unreadable reservation record fail
before reset. [DbPool changelog](../../CHANGELOG.md)

## A reservation from first use to return

1. **Open.** On first remote use the client obtains a service-issued pool identity. Its diagnostic label can
   include machine and process information. Authority comes from the opaque identity bound to its client.
   Reopening a test runner or reusing its PID cannot inherit it. Opening a pool consumes no SQL database.
2. **Reserve.** The client posts an at-most-once Typermedia tommand for that pool and reservation name, with
   a stable request identity, a duration and a bounded wait. Allocate a prepared database, or prepare one
   and then grant it. Persist the grant before returning its connection string and remaining duration. The
   grant starts when the database is ready. Different pools can both ask for `"Orders"` and get different
   databases. Release, expiry and successful preparation wake waiters. Keep today's 45-second admission
   patience and provider capacity of 100 as starting values. Report occupancy and the reason for a wait.
3. **Use and expiry.** Keep today's ordinary 65 seconds, 10 minutes when registering under a debugger, and
   the per-pool duration override. Drive expiry from the SQL server's time. Give the client remaining time
   and account conservatively for call elapsed time on its monotonic clock. A caller never compares two
   machines' UTC clocks. Proposed renewal, if wanted, is an explicit request for one still-live grant. It
   sets a new bounded expiry. Replaying the same renewal returns its prior outcome, and cannot extend twice.
   No process-wide heartbeat. An idle test leaked in a long-lived NCrunch process must lose its databases.
4. **Return.** Root disposal waits for in-flight preparations, closes its local driver pools and returns
   all its reservations in one call. The SQL layers already clear borrowed connection strings and Compze's
   variants in the process that owns them. Keep doing that in the client. The service clears its own driver
   pools separately. The test must finish using its connections before disposing the root. Overrun at
   disposal still reports which reservation expired. [Measurements of returned connections](../server-connections-during-a-full-test-run.md)
5. **Crash or partition.** The grant lasts to its recorded expiry. A broken TCP connection proves neither
   that the test died nor that it stopped using SQL. A test may still have the raw connection string and
   direct SQL access after losing the service. Upon expiry, retire that physical name permanently and give
   the next borrower another one. A resumed test can never connect through its old string to the next
   borrower's database. Ordinary explicit return permits reuse after the test relinquishes access and a
   successful reset. Track retired databases against disk limits and expose blockers if cleanup cannot progress.

The durable key is the pool, reservation name and grant identity. A late release or renewal affects only
that grant. An unknown or closed pool identity cannot create a new reservation. Retain the outcome of a
reserve while its pool is open, including its expiry. Bound unused pool identities and requests still waiting
for a database. `TessageNotExecutedException` permits retry under the original deadline.
`TessageOutcomeUnknownException` or cancellation after dispatch can mean that the grant committed.
Use the same identity to reconcile or return it. Disposal closes the pool against delayed requests. If the
client disappears, a committed, unobserved grant expires. Suppress an ambient test transaction around remote
pool operations, as today's reset does. They must survive a rollback of the business transaction under test.

During an outage, previously issued connection strings remain usable directly against SQL for their granted
term. A new reservation or renewal fails within its deadline and identifies the service address, provider and
failure. A release whose outcome remains unknown reports that fact. Expiry bounds recovery. The client never
starts a competing service or switches to the old machine-wide allocator.

## Preparing and reclaiming databases

On an ordinary return, the first implementation may mark the database dirty and reset it on the next reserve,
as today. Measure this before choosing eager cleanup. Moving the reset to just after return may improve
latency when a prepared database is waiting, but it costs the server the same DDL and might compete with
tests in progress. Never advertise a database as ready while a reset is in flight. A failed reset stays
unavailable. The provider may repair or recreate it before another grant.

- PostgreSQL removes the user schemas and recreates `public`. Microsoft SQL Server drops the test objects and
  restores read-committed snapshot isolation. MySQL drops and recreates the database. Keep their observable
  empty-database guarantees. A database with empty tables left in it fails that contract.
- On ordinary return the client clears the pools in its own process. An unexpected connection that still uses
  the database is a reason to postpone cleanup or retire the physical name. In particular a driver's clear
  call can arrange to close a checked-out connection only when the borrower gives it back.
- On an **expired grant**, retire the database, then reclaim it once the provider can exclude further access
  under the retired identity and establish it is safe to drop. The implementation must account for MySQL
  connections that can address a different schema than their default. Waiting for the first empty connection
  snapshot permits a reconnect in the gap before the drop.
- On a **service-owned orphan**, use a durable record of intent written before creation, a separate service
  naming scheme and its unique physical identity to reconcile creation or retirement interrupted by a crash.
  Drop only proven, retired DbPool databases. Retain the identity so that its physical name cannot be allocated
  again. Unknown prefix matches, the administration catalogue, application databases and live grants stay
  outside the drop set. Report unknown databases for investigation.

### The transition from machine-wide reservations

The current allocator shares `DbPoolState` on one machine. `ReservingProcess` can notice a local PID's exit
and otherwise relies on expiry. Two machines can independently reserve and reset the same v4 database.
The new owner starts with a distinct physical naming scheme on each SQL instance and an empty catalogue.
Do not import either machine's reservations or reset any v1–v4 database as part of service startup.

Legacy pools can coexist under their old naming schemes. Until migrated, run those pools against a given SQL
instance from one machine at a time. Upgrade one test consumer, verify its new grants, then migrate the other
consumers and worktrees. Before retiring a legacy format, an administrator must be able to fence its legacy
clients on every machine, including dormant builds that can restart. Drain outstanding work and disable those
clients' access to that instance, or take an exclusive maintenance window. Then record the retired formats
and allow the service to reclaim only database identities verified as belonging to them. Require no remaining
connections and use a provider-safe drop while that fence holds. A restart of the service must not re-enable
a legacy format or widen this permission. When a format cannot be fenced or its ownership established,
report it and leave it alone. New versions' managed orphans can be reclaimed without repeating the legacy cutover.

This distinction matters even with a single service. An old consumer can reserve a database, close its last
connection, and open another legitimately a moment later. Nothing in that service or SQL's connection list
reveals the legacy reservation. The reported PostgreSQL inventory alone was about 45 GB for v3; recovering
that disk is worthwhile only after active legacy tests are protected. [Existing allocator](../../_private/DbPoolMachineWideState.cs)

### Hand-started sandboxes

A reservation name today is private to one `DbPool`. It lets two components of a test reopen the same
database. A human opening the same sandbox tomorrow would need a stable identity across processes, retention
past test expiry, a right to reopen it, and an explicit decision about when to erase its data. Propose keeping
hand-started sandboxes out of the first service. The tooling can continue using its dedicated sandbox databases.
A later sandbox feature could share the service's administration and provider machinery while giving persistent
sandboxes a lifecycle and capacity of their own.

## Source and release boundary

Keep DbPool in the Compze repository, in its own service sproj beside the current libraries. Its release cadence
and the version installed on any given machine are independent of changes to the rest of Compze. This reflects
both directions of development dependency. The service consumes released Compze.Hosting and Tessaging
capabilities. Compze itself exercises DbPool during its integration tests. The PostgreSQL provider already pins
the exact Compze SQL packages whose internals it uses. One checkout can verify a coordinated change before
the packages ship. [PostgreSQL provider changelog](../../../Compze.DbPool.PostgreSql/CHANGELOG.md)

| Shipped component | Responsibility |
| --- | --- |
| `Compze.DbPool` and existing provider NuGets | The test-facing pool lifetime, familiar registration and direct use. The three remote providers select their engine and clear local driver pools. The SQLite package implements both local variants. |
| Remote client and service contracts | Share the small set of mapped request and reply types and protocol versions between the executable and the remote provider packages. Keep remote transport dependencies off SQLite's restore path. The client's Tessaging composition is private and independent of the test host it may be helping to construct. |
| DbPool service executable and OS packages | Own installation, SQL administration, reservations and maintenance. Move server SQL reset and provisioning to this side of the process boundary. A service release supplies installable versions and a foreground executable for CI. |
| Compze.Hosting, Tessaging and Compze SQL | Own the network registry, TCP transport, serializers and production domain database declarations. A production SQL application has no dependency on the service. |

Version three things independently: NuGet APIs, the client/service protocol, and the catalogue on disk.
Negotiate the DbPool protocol at connection time and refuse unsupported versions before a mutation. Give an
actionable diagnostic including the installed service and client versions where known. A Tessaging framing
mismatch may occur before DbPool can speak; surface it at that layer, with address and expected wire version.
Specify and test which previous client can communicate with each service release. A catalogue upgrade must
preserve live grants and ownership, and an older service must refuse a newer catalogue it cannot read.

The TCP transport and across-machines registry used here were tried together on `origin/tcp-protocol`
at `6651f7fa1`; this proposal starts from `main` at `c7f8de5d6`. Implementation depends on those capabilities
reaching a released Compze version. Compze worktrees that speak a different wire run a matching foreground
service against an isolated SQL instance in CI. A package upgrade never upgrades an installed LAN service.

## Evidence required before switching the shared servers

| Exercise | What has to hold |
| --- | --- |
| Run overlapping tests from workstation and threadripper | The same reservation name in different pools yields isolated data on all three providers. Try a second service using a different DNS alias for the same SQL instance. Only the lock holder can allocate or reset. |
| Kill, partition and resume | Kill a client, leave a hung test in a live runner, lose a reply after grant, cancel in the database queue and during DDL, break the owner's SQL connection during DDL, and restart or upgrade the service with a live grant. A delayed request, worker or stale SQL connection string must never affect another borrower's database. |
| Exercise real consumers | Reopen a named domain database on a root clone. Run the direct ADO.NET example, dispose after an overrun, return checked-out then idle driver connections, and rerun SQLite disk and memory with the service stopped. Install an empty service, configure it afterwards and upgrade it with its configuration and a grant in place. |
| Exercise migration | Keep a legacy test alive between connections while the service starts and scans. It must keep its database. Validate cleanup after retirement with an unrelated lookalike database present. Simulate an interrupted create/drop and an unreadable catalogue. |
| Measure the critical path | Compare today's allocator and the service on the **same SQL servers**, clients, combination matrix and parallelism. Record first and repeated `ConnectionStringFor`, warm reserve and return p50/p95/p99, reset and queue time, throughput, full-suite duration, peak SQL connections and disk growth. Compare repeated matched runs and report their variation. Run both a single client and two contending machines after the isolation tests pass. |

An earlier 4,940-test run took 172.2 seconds using threadripper's SQL servers versus 96.6 seconds with local
servers. That compares two deployments of today's pool and measures no service overhead. The TCP lab's 2–4 ms
tuery measures no SQL reset either. Keep same-name lookups entirely local. First use may open a pool, then
reserve; subsequent new names need one remote reserve and disposal one return for all names. Benchmark the
simple reset policy first. Target full-suite time within baseline run-to-run variation at the same concurrency,
with no connection-count regression. If a repeatable slowdown remains, put its measured size and cause to
Magnus before cutover. [MySQL reset measurements](../../../Compze.DbPool.MySql/dev_docs/why-resets-take-seconds-on-mysql.md)
and [server connection measurements](../server-connections-during-a-full-test-run.md).

## Decision record

The design discussion is on topic `53c0e41862cd4ee0a8e52eeb0eecd3a4`. Its two concrete incidents are
`2cb9c71ea2ae425d9df3b610f5a5b103` (two machines reset the same database) and
`85619f96fbc04002ae9e921ea27072c3` (older formats accumulate). The November decision to use Tessaging
for these tests still applies, including tests of Tessaging itself. Separate release cadence, one LAN service,
one configured instance per engine initially, locally implemented SQLite, manual installation and a
configuration file read on startup are Magnus's directions. The remaining choices above are proposals.
