# One DbPool service for the LAN

One process hosts a **Tessaging endpoint over TCP** for up to one PostgreSQL, one MySQL and one SQL Server
instance. For each instance, the service takes an exclusive lock, records reservations in a table on that
instance, and commits each grant before replying with a connection string. Tests connect directly to SQL.
Both SQLite providers stay local.

## Ownership and database state

Use one dedicated, unpooled connection per SQL instance for the ownership lock and reservation-table writes.
Every service version takes the same lock, even when two configurations reach the instance through different
addresses.

| PostgreSQL | MySQL | SQL Server |
| --- | --- | --- |
| `pg_try_advisory_lock` in `postgres`, with the table in a dedicated schema there | `GET_LOCK` with a fixed key | `sp_getapplock` in `master`, with a fixed resource and principal and `Session` ownership |

Each row identifies a physical database. The service records **Preparing** before a worker starts creating or
resetting it. The owner marks it **Ready** only after the worker succeeds.

```text
Ready → Reserved → Needs reset → Preparing → Ready
Reserved  → Retired    on expiry
Preparing → Retired    if the reset outcome is unknown
```

## From the test

Upgrade the provider package and configure one service address. Both `PgSqlTestDatabases()` and
`DbPool(...).PgSqlDbPoolSqlLayer()` keep their existing meanings.

| Existing C# call | Today | With the service |
| --- | --- | --- |
| First `pool.ConnectionStringFor("Orders")` | Reserve from machine-wide state and reset in the test process. | Reserve a ready database over TCP. |
| `root.Dispose()` | Release in machine-wide state. | Clear this process's driver pools and return all of the root's reservations in one call. |

1. **Open.** The client discovers the endpoint through the configured registry address and obtains one
   service-issued pool ID per root. A reused PID cannot inherit a reservation.
2. **Reserve.** Each new name takes one network call. Wait for a ready database or prepare one within the
   provider's limit. Record the pool ID, reservation name, request ID and expiry on the row. Commit, then
   reply. Repeated lookups of the same live name are local.
3. **Return.** Commit the pool's live grants as **Needs reset**, then acknowledge. Workers run the provider's
   reset SQL in the background on separate connections. Other ready databases can be granted meanwhile.
4. **Expire.** Use the SQL server's clock and today's duration (65 seconds, 10 minutes under a debugger,
   or the caller's override). A hung test gets no automatic renewal. Retire the expired physical name
   permanently and allocate a different one. A resumed test with its old string cannot write into the next
   borrower's database. Drop the retired database once access has drained.

## Failure and cutover

- **Lock connection lost.** Stop granting on that instance. Reacquire the lock, reread the table, honor live
  grants and retire databases left in **Preparing**. A late worker can only affect the retired name.
  An unreadable table leaves that provider unavailable.
- **Reply lost.** Keep request outcomes for the pool's lifetime. Reconcile a timeout or cancellation by pool
  and request ID. A retry cannot reserve twice or revive a closed pool. During an outage, live borrowers
  retain direct SQL access until expiry.
- **Migration.** Use new physical names. Reclaim legacy databases once their consumers are drained and cannot
  reconnect. A legacy test can hold a reservation between connections. Before switching the shared servers,
  compare reservation latency and full-suite time on the same instances at the same concurrency.

## First release

One executable in its own Compze sproj with an independent release cadence. Start it by hand or register it
as a Windows service. Edit SQL connection strings in a configuration file and restart. Use the TCP transport
and across-machines registry from `tcp-protocol` on the trusted LAN.

**Later work** includes MSI/WinGet, Linux packaging and explicit renewal. Authenticated, encrypted transport
is **required before use outside the trusted LAN** because replies can carry SQL credentials. Persistent
named sandboxes and multiple instances per engine are deferred.
