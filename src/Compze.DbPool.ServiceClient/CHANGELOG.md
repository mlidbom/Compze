# Changelog

All notable changes to Compze.DbPool.ServiceClient will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.7.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- **A request leaves no connection waiting out its close:** the client aborts each connection once it has read the answer. A connection closed in the usual way kept its client port for two minutes on Windows, so some 130 requests a second from one machine to a service on that machine used up its ports, and connects failed with "Only one usage of each socket address".

## 0.7.0-alpha

- **Talks to the DbPool service over a protocol of its own,** at the same port, 7531, in place of Compze's Tessaging and the service's registry server: TCP, a connection for each request, JSON, and the protocol's version in each request. A breaking change, as an alpha's may be: it needs a DbPool service of this release, and a service of another release refuses it, saying which version each speaks. Upgrade the service and this package together. It no longer depends on Compze.Tessaging, Compze.Hosting, Compze.Serialization.SystemTextJson, Compze.DependencyInjection.Microsoft or Compze.TypeIdentifiers.DependencyInjection.
- A pool names itself as it opens at the service, so that opening it again, after an answer that was lost, opens no second pool.
- The first search for the service fails at once, with `DbPoolServiceNotFoundException`, when what answers at its address is no DbPool service of this version, such as an older service.
- A synchronous reservation from a service that stops answering ends after 45 seconds, also while every thread-pool thread is busy: the socket's own timeout ends it.
- **Needs Compze.DbPool.Service 0.5.0-alpha or later,** which speaks the same protocol: upgrade the services the pools use with the client.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **A pool that sets the schemas up asks the DbPool service for each database with the tables its containers declared.** A service of version 0.3.5 or older lends it empty, and the pool creates the tables itself, in the test's process.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.11.0-alpha (was 0.10.0-alpha), Compze.Tessaging 0.26.2-alpha (was 0.26.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- A pool can reserve from the DbPool service named by `CompzeDbPoolService` when the machine name resolves to several addresses and only a later address answers. The test build can use the machine name even when the service listens only on IPv4.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.1-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Removed `COMPOSABLE_DBPOOL_SERVICE`:** a pool reserves from the DbPool service its test project's build property `CompzeDbPoolService` names, else from the one on this machine. A breaking change, as an alpha's may be: where the variable named a service, the property names it instead, in the test projects or a `Directory.Build.props`. A harness that starts a service on a port the operating system picks passes its address to the build, as `dotnet test -p:CompzeDbPoolService=127.0.0.1:52817` does.

## 0.4.0-alpha

- **A test project names its DbPool service with the build property `CompzeDbPoolService`,** such as `<CompzeDbPoolService>threadripper:7531</CompzeDbPoolService>`, in its project file or a `Directory.Build.props`. This package's build file, in `buildTransitive`, puts it in the project's runtimeconfig.json, so a project that references the package through a provider gets it too. It goes before `COMPOSABLE_DBPOOL_SERVICE`, which goes before the service on the test's own machine. A setting that isn't host:port fails the pool's creation, naming where it came from.
- A message about a DbPool service not found no longer says that a pool's registration named it: Compze.DbPool's registrations no longer can.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.DbPool 0.10.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.2-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.26.0-alpha (was 0.25.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.1-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Tessaging 0.25.2-alpha (was 0.25.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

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
