# Changelog

All notable changes to Compze.DbPool.ServiceClient will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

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
