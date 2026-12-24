# Specifications that hold every thread-pool thread

Each specification here runs one synchronous operation of a surface while every thread-pool thread of the process is held
(`Threading.EveryThreadPoolThreadHeld`, in Compze.Tests.Infrastructure). An operation that finishes needs no pool thread. One that
waits for one stalls whenever the pool is busy, as it is under load, and fails here at once: its timeout names the stack the
call waited in. Two use the hold for another purpose: see [pending TCP connections](#pending-tcp-connections).

- **The list is complete by policy.** `CodePolicies.EveryThreadPoolThreadHeldNamespacePolicy`, in Compze.Tests.CodePolicies, fails when
  a test project holds the pool outside its `WithEveryThreadPoolThreadHeld` namespace, or when a specification here doesn't.
- **One class per surface, one fact per operation.** A gap is a surface without a class, or an operation without a fact.
- **A stall not yet fixed is skipped, naming its topic.**
- **Run both suites** with `C-Test -Filter "FullyQualifiedName~.WithEveryThreadPoolThreadHeld."`. The
  specifications for the database providers' own connections belong to Compze.DbPool.

On Linux with PostgreSQL, MySQL or SQL Server, start the filtered test run with
`DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1` in its environment. CI runs each suite in a test process of its own
with that setting. The ordinary test processes and the DbPool service use the runtime default.

## The checklist, 2026-12-04

At the time of this checklist, Linux CI covered every DI container and all three transports. Windows CI covered
SQLite and threadripper covered the servers. “passes” meant both operating systems. SQLite included memory and files.

| Surface | Operation | SQLite | PostgreSQL | MySQL | SQL Server |
|---|---|---|---|---|---|
| `The_local_typermedia_navigators`, with synchronous handlers | the session's and the independent navigator's tuery and tommand | passes | passes | passes | passes |
| `The_local_typermedia_navigators`, with handlers registered in their asynchronous forms, which await | the same, each rejected at once | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_tevent_publishers`, with a synchronous participation handler | publish through the unit of work's and the independent publisher | passes | passes | passes | passes |
| `The_tevent_publishers`, with a participation handler registered in its asynchronous form, which awaits | the same, each rejected at once | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_remotable_typermedia_navigator_calling_another_process` | get, post with and without a result, navigate, a deadline passing, a cancel | passes | passes | passes | passes |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint`, with synchronous handlers | get, post with and without a result, a deadline passing, a cancel | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint`, with handlers registered in their asynchronous forms | get, post with and without a result, each rejected at once | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_network_endpoint_registry` | open one on a registry server in another process, and list what another registry announced | passes | the same | the same | the same |
| `The_typermedia_client_connecting_to_another_process` | a pure client's first `Connect`, which opens its connection | passes | the same | the same | the same |

## The stalls and their causes

The stack each timeout named, and the topic each skip names:

- **Handlers that await, called synchronously,** fixed 2026-12-03 in Compze.Tessaging: `LocalTypermediaNavigatorSession.Execute`
  and `UnitOfWorkTeventPublisher.Publish` waited for the handler's task, and a synchronous `Get` or `Post` of a type the
  endpoint serves itself waited for the asynchronous loopback. A synchronous call now runs only handlers registered in their
  synchronous form, on the calling thread, and rejects one registered asynchronously at once, before any handler runs.
  [A synchronous call that waits for an asynchronous handler: refuse it?](cloyt:topic?id=475f0f43cf5e4d8a8340058093a45a76).
- **A pure client's first `Connect` over HTTP,** until Compze dropped its HTTP transport on 2026-12-05: .NET opens every
  new HTTP/1.1 connection on the pool (`HttpConnectionPool.InjectNewHttp11ConnectionAsync`), and a first `Connect` opened
  one. Accepted for HTTP, so skipped there; named pipes and TCP pass.
  [Tessaging: synchronous calls that need no thread-pool thread?](cloyt:topic?id=274330df508746019883f3673acaf4b2).
- **Linux database sockets.** With the runtime default, a synchronous call on a server connection can wait for a worker
  to receive its reply. CI observed this even on connections used only synchronously. Inline socket completions let the
  socket event thread wake the caller. The [Linux socket investigation](../../../dev_docs/synchronous-database-sockets-on-linux.md)
  records the driver behavior and the experiments.
  [Linux: a synchronous database call after asynchronous use of its connection rarely needs a pool thread](cloyt:topic?id=f524b819fa394b3895c9023481a26c01).

## Pending TCP connections

Two specifications hold the pool to prevent a TCP listener in this process from accepting, while a client makes connections to
it and resets them at once (`WithEveryThreadPoolThreadHeld.TcpConnectionResetsBeforeAccept`). The connections wait in the listening socket's queue,
reset, as they do whenever a server is too busy to accept. On Windows, accepting such a connection fails, for that connection
alone. Each specification shows that the listener goes on accepting the connections after them. Both failed on Windows before
2026-12-05, when the listeners stopped accepting at the first such failure.

| Listener | Once the pool is released |
|---|---|
| `An_endpoint_listening_over_TCP_whose_clients_reset_connections_waiting_to_be_accepted` | a client connecting after them receives a response |
| `An_endpoint_registry_server_whose_clients_reset_connections_waiting_to_be_accepted` | a registry opened after them lists an address another announced |
