# Changelog

All notable changes to Compze.DbPool.Service will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.1.0-alpha

- Initial pre-release: a .NET tool that owns a PostgreSQL, a MySQL and a SQL Server instance, and lends their empty databases to the DbPools of every machine on a trusted network. `compze-dbpool-service run` runs it in the foreground, as its configuration file says.
  - It runs as a Windows service too, or as a child process of a consumer's own, such as one that runs its own SQL server: `run --configuration <file> --address-file <file> --stop-when-stdin-closes`, with the registry server's port 0, writes the value for `COMPOSABLE_DBPOOL_SERVICE` to the address file once it runs, at a port the operating system picked, and stops when its standard input ends.
  - It keeps the reservations in memory. Restarted, it resets the databases of its pool that it finds, and lends them again.
