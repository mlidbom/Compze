# Compze.DbPool.Service

The DbPool service: one process on a trusted network that owns a PostgreSQL, a MySQL and a SQL Server instance, and lends
their empty databases to the tests of every machine there, through [Compze.DbPool](https://www.nuget.org/packages/Compze.DbPool)'s
providers.

- **One owner per instance:** the service holds a lock on each instance, on a connection of its own, so a second service
  can't lend the same databases, on whatever address it reaches the instance.
- **Reservations in memory:** a restarted service retires every database of its pool that it finds, never lends it again,
  and drops each once nothing is connected to it. A test that holds one through the restart keeps it undisturbed.
- **Ready databases:** a returned database is emptied in the background, so the next test is lent one already empty.
- **Reservations end:** a database whose reservation ends before its pool returns it is never lent again, and is dropped
  once nothing is connected to it.

## Running it

```powershell
dotnet tool install --global Compze.DbPool.Service --prerelease
compze-dbpool-service run
```

The first run writes a configuration file to fill in, `%ProgramData%\Compze.DbPool.Service\configuration.json`: the address
of the machine the tests connect to, the port of the service's registry server, and the master connection string of each SQL
instance. A change takes a restart. `run --configuration <file>` reads another file.

Each master connection string's login must be allowed to create and drop databases. The tests connect with it too, so its
host must be a name they can reach.

**A PostgreSQL server on Windows wants `lc_messages = 'C'`:** otherwise each new connection's backend walks every Windows
locale to resolve the locale's name, which took about a third of PostgreSQL's processor time in Compze's specifications. It
changes only the language of the server's messages, and needs no restart:

```sql
ALTER SYSTEM SET lc_messages = 'C';
SELECT pg_reload_conf();
```

On each machine whose tests use it, set `COMPOSABLE_DBPOOL_SERVICE` to the service's machine and port, such as
`threadripper:7531`. A test on the service's own machine finds it at port 7531 without it.

**The service authenticates nobody and encrypts nothing,** and its answers carry the SQL connection strings, credentials
included. Run it only on a network where that is acceptable.

## License

Apache-2.0
