# Changelog

All notable changes to Compze.DbPool.ServiceClient will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.3.0-alpha

- **A pool that returns its databases no longer closes this process's connections to them,** so that the next pool in the process to borrow one reuses them. The driver closes a connection once it has been idle for 10 seconds on PostgreSQL and MySQL, and keeps none open for good, whatever service lent the database; SqlClient closes one after 4 to 8 minutes. A full Compze run on the three servers started 28% fewer PostgreSQL sessions, 38% fewer MySQL connections and 61% fewer SQL Server logins, with more connections open at its peak.
- **A pool reserves from the DbPool service its registration names,** with Compze.DbPool's `DbPoolServiceAddress`, whatever `COMPOSABLE_DBPOOL_SERVICE` says. A message about a service not found says where its address came from: the registration, the variable, or this machine's default.
- **A pool that finds no DbPool service on its own machine names the one installed there,** and how to start it: the Windows service `Compze.DbPool.Service`, with `Start-Service Compze.DbPool.Service` in an elevated prompt, or the scheduled task `Compze.DbPool.Service`, with `Start-ScheduledTask Compze.DbPool.Service`. `DbPoolServiceNotFoundException`'s message, and the message of a service gone for 30 seconds, say it before how to start any service.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.9.0-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.3-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.1-alpha (was 0.25.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.1-alpha

- **Fixed: a process's first reservation from a DbPool service needs no thread-pool thread.** Finding the service, with the check that its registry server answers and the wait for the registry to list it, and connecting to it waited for asynchronous work, so a test's first `ConnectionStringFor` stalled while the other tests kept every pool thread busy. All of it is synchronous now, and the first reservation completes with every pool thread held.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.24.0-alpha (was 0.23.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- **A missing DbPool service is told within a few seconds,** with the new `DbPoolServiceNotFoundException`, rather than after the 30 seconds a reservation waited before. The first time a process looks for the service, a name that doesn't resolve and nothing listening at the address fail at once, and a registry server that announces no DbPool service fails after 5 seconds. The message says which, and how to start a service. A consumer can catch it, to tell its users how to start the service it uses. Once the process has found the service, a restart of the service still fails no reservation for 30 seconds.
- **Requires newer minor versions of other Compze packages:** Compze.Tessaging 0.23.0-alpha (was 0.22.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.1.0-alpha

- Initial pre-release: how the PostgreSQL, MySQL and SQL Server providers of Compze.DbPool reserve their databases from a DbPool service, which `COMPOSABLE_DBPOOL_SERVICE` names, or which runs on the same machine at port 7531.
