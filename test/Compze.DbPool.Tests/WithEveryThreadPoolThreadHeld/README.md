# Specifications that hold every thread-pool thread

These specifications cover DbPool and the database providers' own connections. The
[integration checklist](../../Compze.Tests.Integration/WithEveryThreadPoolThreadHeld/README.md) explains how to run
both suites and how the code policy keeps the list complete.

## The checklist, 2026-12-04

Linux CI covers every DI container. The three servers run these specifications in dedicated test processes with
`DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1`. Windows CI covers SQLite, and threadripper covers the servers.

| Surface | Operation | SQLite | PostgreSQL | MySQL | SQL Server |
|---|---|---|---|---|---|
| `The_DbPool` | the first `ConnectionStringFor` a name, reserving and resetting its database; a later one | passes | passes | passes | passes |
| `A_provider_connection_that_has_only_run_commands_synchronously` | two hundred synchronous commands, one after the other | no socket | passes | passes | passes |
| `A_provider_connection_that_has_run_a_command_asynchronously` | the same | no socket | passes | passes | passes |

After asynchronous setup, xUnit can enter the specification on the connection's socket event thread.
`EveryThreadPoolThreadHeld.RunAsync` hands the hold to a worker so the event thread can receive the replies.
The synchronous commands still run on their own thread with every worker held. The
[Linux socket investigation](../../../dev_docs/synchronous-database-sockets-on-linux.md) records the results
for both connection histories.
