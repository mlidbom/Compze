# Specifications that hold every thread-pool thread

The DbPool's and the database providers' own: see Compze.Tests.Integration's `WithEveryThreadPoolThreadHeld/README.md` for
what these are, the policy that keeps the list complete, and the rest of the checklist.

## The checklist, 2026-12-03

Linux: CI, every DI container. Windows: CI for SQLite; threadripper for the servers, with the Microsoft container.

| Surface | Operation | SQLite | PostgreSQL | MySQL | SQL Server |
|---|---|---|---|---|---|
| `The_DbPool` | the first `ConnectionStringFor` a name, reserving and resetting its database; a later one | passes | passes | passes | passes |
| `A_provider_connection_that_has_only_run_commands_synchronously` | two hundred synchronous commands, one after the other | no socket | Windows passes; Linux skipped | the same | the same |
| `A_provider_connection_that_has_run_a_command_asynchronously` | the same | no socket | Windows passes; Linux skipped | the same | the same |

**Linux skips the connection that ran a command asynchronously:** a synchronous call on its socket now and then waits for a
free pool thread, a race in .NET's socket emulation (`TheLinuxSocketRace`). It showed once in 2,400 commands on PostgreSQL,
in one CI run of two. Topic `f524b819fa394b3895c9023481a26c01`.

**Linux skips the connection that ran commands synchronously only, too:** .NET emulates its synchronous calls on Linux as
well. Npgsql connects with the socket non-blocking, and SqlClient's managed network layer reads synchronously over asynchronous
reads. The race stalled it on 2026-12-04 on PostgreSQL, in CI run 47237308248, and on SQL Server, in CI run 47249240259.
