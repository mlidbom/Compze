# Specifications that hold every thread-pool thread

These specifications cover DbPool and the database providers' own connections, and the DbPool service's, which
Compze.DbPool.Service.InternalSpecifications holds in its namespace of the same name. The
[integration checklist](../../Compze.Tests.Integration/WithEveryThreadPoolThreadHeld/README.md) explains how to run
both suites and how the code policy keeps the list complete.

## The checklist, 2026-12-04

Linux CI covers every DI container. The three servers run these specifications in dedicated test processes with
`DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1`. Windows CI covers SQLite, and threadripper covers the servers.

| Surface | Operation | SQLite | PostgreSQL | MySQL | SQL Server |
|---|---|---|---|---|---|
| `The_DbPool` | the first `ConnectionStringFor` a reservation name, reserving and resetting its database | passes | passes since 2026-12-04; stalled before when the service connection had to open | same | same |
| `The_DbPool.after_a_first_ConnectionStringFor_a_reservation_name` | a later `ConnectionStringFor` the same reservation name | passes | passes | passes | passes |
| `A_provider_connection_that_has_only_run_commands_synchronously` | two hundred synchronous commands, one after the other | no socket | passes | passes | passes |
| `A_provider_connection_that_has_run_a_command_asynchronously` | the same | no socket | passes | passes | passes |
| `A_pool_reserving_from_a_service_in_another_process`, in Compze.DbPool.Service.InternalSpecifications | a pool's first reservation, the process's first from that service: finding it through its registry, connecting, reserving | no service | passes since 2026-12-04; stalled before | the same | the same |

**The first connection to the DbPool service needed a worker, on Windows as well as Linux, until 2026-12-04.**
`DbPoolServiceConnection.TheServicesEndpoint` waited synchronously for asynchronous work: the check that the registry
server answers, the registry across machines itself, and the connect to the service. On Windows, the first PostgreSQL
reservation waited 30 seconds with every worker held and finished 296 ms after release. All three are synchronous now,
and `A_pool_reserving_from_a_service_in_another_process` makes a process's first reservation from a service with every
worker held. Topic `2170db22a9a5477bb7c9b4ceeb41ee65`.

After asynchronous setup, xUnit can enter the specification on the connection's socket event thread.
`EveryThreadPoolThreadHeld.RunAsync` hands the hold to a worker so the event thread can receive the replies.
The synchronous commands still run on their own thread with every worker held. The
[Linux socket investigation](../../../dev_docs/synchronous-database-sockets-on-linux.md) records the results
for both connection histories.
