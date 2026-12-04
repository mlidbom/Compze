# Specifications that hold every thread-pool thread

These specifications cover DbPool and the database providers' own connections. The
[integration checklist](../../Compze.Tests.Integration/WithEveryThreadPoolThreadHeld/README.md) explains how to run
both suites and how the code policy keeps the list complete.

## The checklist, 2026-12-04

Linux CI covers every DI container. The three servers run these specifications in dedicated test processes with
`DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1`. Windows CI covers SQLite, and threadripper covers the servers.

| Surface | Operation | SQLite | PostgreSQL | MySQL | SQL Server |
|---|---|---|---|---|---|
| `The_DbPool` | the first `ConnectionStringFor` a reservation name, reserving and resetting its database | passes | stalls if the service connection must open | same | same |
| `The_DbPool.after_a_first_ConnectionStringFor_a_reservation_name` | a later `ConnectionStringFor` the same reservation name | passes | passes | passes | passes |
| `A_provider_connection_that_has_only_run_commands_synchronously` | two hundred synchronous commands, one after the other | no socket | passes | passes | passes |
| `A_provider_connection_that_has_run_a_command_asynchronously` | the same | no socket | passes | passes | passes |

**The first connection to the DbPool service needs a worker on Windows as well as Linux.** If the process has yet
to connect, `DbPoolServiceConnection.TheServicesEndpoint` waits synchronously for asynchronous work. On Windows,
the first PostgreSQL reservation waited 30 seconds with every worker held and finished 296 ms after release.
The three server providers share this connection path. The specification stays enabled. Topic `2170db22a9a5477bb7c9b4ceeb41ee65`.

After asynchronous setup, xUnit can enter the specification on the connection's socket event thread.
`EveryThreadPoolThreadHeld.RunAsync` hands the hold to a worker so the event thread can receive the replies.
The synchronous commands still run on their own thread with every worker held. The
[Linux socket investigation](../../../dev_docs/synchronous-database-sockets-on-linux.md) records the results
for both connection histories.
