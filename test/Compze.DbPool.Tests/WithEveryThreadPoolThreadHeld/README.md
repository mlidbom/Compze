# Specifications that hold every thread-pool thread

The DbPool's and the database providers' own, and the DbPool service's, which Compze.DbPool.Service.InternalSpecifications holds
in its namespace of the same name: see Compze.Tests.Integration's `WithEveryThreadPoolThreadHeld/README.md` for what these are,
the policy that keeps the list complete, and the rest of the checklist.

## The checklist, 2026-12-03

Linux: CI, every DI container. Windows: CI for SQLite; threadripper for the servers, with the Microsoft container.

| Surface | Operation | SQLite | PostgreSQL | MySQL | SQL Server |
|---|---|---|---|---|---|
| `The_DbPool` | the first `ConnectionStringFor` a name, reserving and resetting its database; a later one | passes | passes | passes | passes |
| `A_provider_connection_that_has_only_run_commands_synchronously` | two hundred synchronous commands, one after the other | no socket | Windows passes; Linux skipped | passes | passes |
| `A_provider_connection_that_has_run_a_command_asynchronously` | the same | no socket | Windows passes; Linux skipped | the same | the same |
| `A_pool_reserving_from_a_service_in_another_process`, in Compze.DbPool.Service.InternalSpecifications | a pool's first reservation, the process's first from that service: finding it through its registry, connecting, reserving | no service | passes since 2026-12-04; stalled before | the same | the same |

**Linux skips the connection that ran a command asynchronously:** a synchronous call on its socket now and then waits for a
free pool thread, a race in .NET's socket emulation (`TheLinuxSocketRace`). It showed once in 2,400 commands on PostgreSQL,
in one CI run of two. Topic `f524b819fa394b3895c9023481a26c01`.

**Linux skips PostgreSQL's connection that ran commands synchronously only, too:** Npgsql connects with the socket
non-blocking, and setting it blocking again leaves .NET emulating it on Linux, as it does a socket used asynchronously. The
race stalled it once, in CI run 47237308248 on 2026-12-04.
