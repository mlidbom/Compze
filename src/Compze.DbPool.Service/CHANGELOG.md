# Changelog

All notable changes to Compze.DbPool.Service will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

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
