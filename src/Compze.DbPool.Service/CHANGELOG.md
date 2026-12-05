# Changelog

All notable changes to Compze.DbPool.Service will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.5.2-alpha

- **Built with Compze.DbPool 0.13.0-alpha and Compze.DbPool.ServiceClient 0.7.2-alpha,** which the tool carries, and with them Compze.Threading.Interprocess 0.17.0-alpha. The databases the service lends keep their names: DbPool's new format of its reservations applies to SQLite's pools alone. Nothing else changes for those who run it.

## 0.5.1-alpha

- **Waits for the client to end each connection,** for up to 5 seconds after it has written the answer, rather than closing it first, so that a connection leaves no TIME_WAIT keeping a client's port: with Compze.DbPool.ServiceClient 0.7.1-alpha or later, which aborts the connection once it has read the answer.
- **Fixed: the service stopped taking requests** when a client reset a connection that waited to be accepted, as that client aborts one it gives up on while the service is busy: on Windows, accepting it fails. The service now logs it and goes on.

## 0.5.0-alpha

- **Speaks a protocol of its own,** at its port, in place of Compze's Tessaging and the registry server it ran: TCP, a connection for each request, JSON, and the protocol's version in each request. A breaking change, as an alpha's may be: it serves the Compze.DbPool.ServiceClient of its own release, and refuses another, saying which version each speaks. Upgrade the service and the pools' client together.
- **The configuration file's `RegistryServerPort` is `Port`.** A file that still names `RegistryServerPort` is refused, as any property the service doesn't know is: rename it.
- **Listens on every address of its machine, IPv6 and IPv4,** unless `ListenOn` is a loopback address, so that a machine's name that resolves to its IPv6 addresses first connects at once.
- The tool no longer bundles Compze.Tessaging, Compze.Hosting, Compze.Serialization.SystemTextJson, Compze.DependencyInjection.Microsoft, Compze.TypeIdentifiers.DependencyInjection or Compze.Sql's packages, and needs no ASP.NET Core runtime: it references the ADO.NET drivers itself.
- The service tool bundles Compze.DbPool 0.12.0-alpha and Compze.DbPool.ServiceClient 0.7.0-alpha, which speak this protocol. The pools of an earlier client find no service here, and an earlier service none of this client's: upgrade both together.

## 0.4.0-alpha

- **Keeps the tables of a database returned as it was set up,** and deletes their rows, rather than dropping them: far less work for the server, MySQL's disk syncs above all. A database whose tables its borrower changed is reset to no tables, as every returned database was before, and the service refuses its return, naming the changes and the database's reservation name, so that the pool's disposal fails the test that changed them.
- **Sets the databases it lends up with the tables a pool asks for,** which Compze.DbPool.ServiceClient sends with each reservation of a pool that sets the schemas up, from this version on. A database ready with the same tables is lent first. A pool of an older client asks for none, and gets an empty database, as before.

## 0.3.5-alpha

- The service tool bundles Compze.Tessaging 0.26.1-alpha, Compze.Hosting 0.10.7-alpha and Compze.DbPool.ServiceClient 0.5.1-alpha. These versions can connect by machine name when the first IP address does not answer and a later one does.

## 0.3.4-alpha

- The service tool bundles Compze.DbPool.ServiceClient 0.5.0-alpha. The line the service writes as it starts names the project setting that points pools at it, `<CompzeDbPoolService>…</CompzeDbPoolService>`, rather than `COMPOSABLE_DBPOOL_SERVICE`, which Compze.DbPool.ServiceClient no longer reads. Its README says how a harness that starts the service on a port the operating system picks passes the address to its test projects.

## 0.3.3-alpha

- The service tool bundles Compze.DbPool 0.10.0-alpha and Compze.DbPool.ServiceClient 0.4.0-alpha. Its README says how a test project names the service it reserves from: the build property `CompzeDbPoolService`.

## 0.3.2-alpha

- The service tool bundles Compze.Tessaging 0.26.0-alpha and Compze.Threading.Interprocess 0.16.2-alpha, including the Windows process-lock correction.

## 0.3.1-alpha

- The service tool bundles Compze.Tessaging 0.25.2-alpha and Compze.Threading.Interprocess 0.16.1-alpha, bringing more specific endpoint stop diagnostics and the mutex cancellation fixes to the service.

## 0.3.0-alpha

- **The service logs in a few times in its life, rather than for each database it empties, creates or drops:** its statements run on pooled connections to the master database. On SQL Server, it empties a database on one, which goes into the database and back out, so that no idle session of the service stays in a database it lends. A password login to SQL Server 2025 costs the server about 200 ms of processor time, and the service's logins were a quarter of a test suite's. On PostgreSQL, which empties a database on a connection to it, that connection is still one of its own, closed once the database is empty.
- **`install-logon-task` and `uninstall-logon-task`:** the service as a scheduled task named `Compze.DbPool.Service` that starts when you log on, as you, with no window, and with no elevated prompt to install it. A master connection string may then use your Windows login. Its log goes to `service.log` beside its configuration file. Ending the task, as `Stop-ScheduledTask Compze.DbPool.Service` does, stops the service.
- **`run --stop-when-stdin-closes` also stops when the console it reads ends,** as a console host with no window does when the scheduled task that ran it in one is ended.

## 0.2.5-alpha

- The tool includes Compze.DbPool.ServiceClient 0.2.3-alpha, Compze.Hosting 0.10.4-alpha and Compze.Tessaging 0.25.1-alpha. The bundled Tessaging patch keeps a retiring delivery stream from losing a disconnected subscriber's queued tevent.

## 0.2.4-alpha

- **A service told to stop while one of its statements on SQL Server is under way stops cleanly,** with exit code 0. Each second it checks on SQL Server that it still holds its lock there; a stop that came during that check, or during an attempt to take the lock, crashed it: on Linux with exit code 134.
- **The README says to start a child service with the runtime's default socket completions:** a parent that sets `DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS` removes it from the child's environment, since with it MySqlConnector deadlocks the service as it stops while a MySQL statement is under way.

## 0.2.3-alpha

- The tool includes Compze.DbPool.ServiceClient 0.2.2-alpha, Compze.Hosting 0.10.3-alpha and Compze.Tessaging 0.25.0-alpha. Its endpoint continues to use wire version 3.

## 0.2.2-alpha

- **Built with Compze.DbPool.ServiceClient 0.2.1-alpha, Compze.Hosting 0.10.2-alpha and Compze.Tessaging 0.24.0-alpha,** which the tool carries. The service's announcement of its endpoint in its registry now needs no thread-pool thread. Nothing else changes for those who run it.

## 0.2.1-alpha

- **A lent database's connections are no longer limited to ten,** on SQL Server, PostgreSQL and MySQL: the connection strings the service lends leave the pool's size to the driver, whose default of 100 is what production code gets. A test that used more than ten connections at once waited for one, and could deadlock its own pool.

## 0.2.0-alpha

- **Breaking: a configuration file can't name a pool.** `PoolName` is no longer read, and a file that has it is refused, as is any property the file doesn't know, rather than ignored: remove it. Every service lends the one pool, whose databases are named `compze_dbpool_000001` and on; the databases of another pool name stay on the servers, and may be dropped.
- **A second service on a SQL instance refuses to start,** naming the machine and process of the service that owns the instance. It tries to take the instance's lock for 10 seconds first, since a service killed a moment ago holds it until its server notices. A service that can't reach an instance as it starts, as when its server hasn't started yet, still starts, and goes on trying.

## 0.1.0-alpha

- Initial pre-release: a .NET tool that owns a PostgreSQL, a MySQL and a SQL Server instance, and lends their empty databases to the DbPools of every machine on a trusted network. `compze-dbpool-service run` runs it in the foreground, as its configuration file says.
  - It runs as a Windows service too, or as a child process of a consumer's own, such as one that runs its own SQL server: `run --configuration <file> --address-file <file> --stop-when-stdin-closes`, with the registry server's port 0, writes the value for `COMPOSABLE_DBPOOL_SERVICE` to the address file once it runs, at a port the operating system picked, and stops when its standard input ends.
  - It keeps the reservations in memory. Restarted, it resets the databases of its pool that it finds, and lends them again.
