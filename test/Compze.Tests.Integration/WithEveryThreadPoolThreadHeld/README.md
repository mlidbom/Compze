# Specifications that hold every thread-pool thread

Each specification here runs one synchronous operation of a surface while every thread-pool thread of the process is held
(`Threading.EveryThreadPoolThreadHeld`, in Compze.Tests.Infrastructure). An operation that finishes needs no pool thread. One that
waits for one stalls whenever the pool is busy, as it is under load, and fails here at once: its timeout names the stack the
call waited in. Two use the hold for another purpose: see [listeners kept from accepting](#listeners-kept-from-accepting).

- **The list is complete by policy.** `EveryThreadPoolThreadHeldNamespacePolicy`, in Compze.Tests.CodePolicies, fails when
  a test project holds the pool outside its `WithEveryThreadPoolThreadHeld` namespace, or when a specification here doesn't.
- **One class per surface, one fact per operation.** A gap is a surface without a class, or an operation without a fact.
- **A stall not yet fixed is skipped, naming its topic.**
- **Run both suites** with `C-Test -Filter "FullyQualifiedName~.WithEveryThreadPoolThreadHeld."`. The
  [DbPool checklist](../../Compze.DbPool.Tests/WithEveryThreadPoolThreadHeld/README.md) covers the database providers' own
  connections as well.

On Linux with PostgreSQL, MySQL or SQL Server, start the filtered test run with
`DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1` in its environment. CI runs each suite in a test process of its own
with that setting. The ordinary test processes and the DbPool service use the runtime default.

## The checklist, 2026-12-04

Linux CI covers every DI container and all three transports. Windows CI covers SQLite, and threadripper covers the
servers. “passes” means on both operating systems. SQLite covers SQLite in memory and in a file.

| Surface | Operation | SQLite | PostgreSQL | MySQL | SQL Server |
|---|---|---|---|---|---|
| `The_tevent_store`, on connections only synchronous calls have used | get for update and change, add, get, delete, read a history, stream the ids in creation order, stream every tevent | passes | passes | passes | passes |
| `The_tevent_store`, on a connection an asynchronous unit of work has used | the same | passes | passes | passes | passes |
| `The_tevent_store_with_a_migration_that_replaces_a_stored_tevent` | persist the migrations | passes | passes | passes | passes |
| `The_tevent_store_none_has_used_that_sixty_four_units_of_work_add_users_to_at_once` | sixty-four synchronous units of work at once, each on a thread of its own, reserving the database and interning the tevent types | passes | passes | passes | passes |
| `The_document_db`, on connections only synchronous calls have used | get, get all, get those with given ids | passes | passes | passes | passes |
| | save, get for update and change, delete | passes | passes since 2026-12-03; stalled before | passes | passes |
| `The_document_db`, on a connection an asynchronous unit of work has used | the same | passes | passes | passes | passes |
| `The_schema_creation_of_an_empty_domain_database` | the first unit of work, adding to the tevent store | passes | passes | passes | passes |
| | the first unit of work, saving to the document db | passes | passes since 2026-12-03; stalled before | passes | passes |
| `The_memory_image_state_store_stored_in_tables` | first load, creating the tables; first load and first read of the next memory image, taking the tables' lock | passes | passes | passes | passes |
| | get, bulk read, index lookup, add, get for update and change, delete, load again, write every taggregate anew | passes | passes | passes | passes |
| | refuse synchronous disposal of the memory image | — | covered | covered | covered |
| `The_interner` | intern a type, creating the tables; link a new spelling; get a type by its id; intern it again | passes | passes | passes | passes |
| `The_local_typermedia_navigators`, with synchronous handlers | the session's and the independent navigator's tuery and tommand | passes | passes | passes | passes |
| `The_local_typermedia_navigators`, with handlers registered in their asynchronous forms, which await | the same, each refused at once | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_tevent_publishers`, with a synchronous participation handler | publish through the unit of work's and the independent publisher | passes | passes | passes | passes |
| `The_tevent_publishers`, with a participation handler registered in its asynchronous form, which awaits | the same, each refused at once | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_publishing_of_a_taggregates_exactly_once_tevents` | a unit of work adds a taggregate whose tevent is exactly-once | passes | passes since 2026-12-03; stalled before | the same | the same |
| `The_remotable_typermedia_navigator_calling_another_process` | get, post with and without a result, navigate, a deadline passing, a cancel | passes | passes | passes | passes |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint`, with synchronous handlers | get, post with and without a result, a deadline passing, a cancel | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint`, with handlers registered in their asynchronous forms | get, post with and without a result, each refused at once | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_network_endpoint_registry` | open one on a registry server in another process, and list what another registry announced | passes | the same | the same | the same |
| `The_typermedia_client_connecting_to_another_process` | a pure client's first `Connect`, which opens its connection | passes | the same | the same | the same |

## The stalls and their causes

The stack each timeout named, and the topic each skip names:

- **Document db writes on PostgreSQL**, fixed 2026-12-03 in Compze.DocumentDb.PostgreSql: each write was one command of two
  statements, whose second Npgsql sends from the thread pool. Compze's PostgreSQL connections now refuse such a synchronous
  command at once, naming it. Topic `0d90b1f6553f49d4ba45313bb623533c`.
- **Disposing a memory image kept in tables** used to wait for the keepalive loop on a pool thread.
  The synchronous call now refuses immediately. The container awaits the loop on asynchronous disposal.
  [Synchronous Dispose that waits for asynchronous teardown: do the 2026-11-14 decision now](cloyt:topic?id=8b02c60da62a484099be31acc26b5128).
- **Handlers that await, called synchronously,** fixed 2026-12-03 in Compze.Tessaging: `LocalTypermediaNavigatorSession.Execute`
  and `UnitOfWorkTeventPublisher.Publish` waited for the handler's task, and a synchronous `Get` or `Post` of a type the
  endpoint serves itself waited for the asynchronous loopback. A synchronous call now runs only handlers registered in their
  synchronous form, on the calling thread, and refuses one registered asynchronously at once, before any handler runs. Topic
  `475f0f43cf5e4d8a8340058093a45a76`.
- **A taggregate's exactly-once tevent in a synchronous unit of work,** fixed 2026-12-03 in Compze.Tessaging and
  Compze.Teventive: `TaggregateUnitOfWork.Dispatch` waited for the asynchronous publish to the outbox. The synchronous
  `Publish` now writes the outbox with synchronous commands. Topic `1072e44eed7d471b9258b1dda96f180d`.
- **A pure client's first `Connect` over HTTP,** until Compze dropped its HTTP transport on 2026-12-05: .NET opens every
  new HTTP/1.1 connection on the pool (`HttpConnectionPool.InjectNewHttp11ConnectionAsync`), and a first `Connect` opened
  one. Accepted for HTTP, so skipped there; named pipes and TCP pass. Topic `274330df508746019883f3673acaf4b2`.
- **Linux database sockets.** With the runtime default, a synchronous call on a server connection can wait for a worker
  to receive its reply. CI observed this even on connections used only synchronously. Inline socket completions let the
  socket event thread wake the caller. The [Linux socket investigation](../../../dev_docs/synchronous-database-sockets-on-linux.md)
  records the driver behavior and the experiments. Topic `f524b819fa394b3895c9023481a26c01`.

Where each stall was seen before it was skipped or fixed: the disposal and the exactly-once publishing in CI on Linux, the
handlers that await on Windows with SQLite in memory. Their causes are in Compze's code, so they stall on either OS. The race
is Linux's alone.

## Listeners kept from accepting

Two specifications hold the pool to keep a TCP listener of this process from accepting, while a client makes connections to
it and resets them at once (`ConnectionsResetWhileWaitingToBeAccepted`). The connections wait in the listening socket's queue,
reset, as they do whenever a server is too busy to accept. On Windows, accepting such a connection fails, for that connection
alone. Each specification shows that the listener goes on accepting the connections after them. Both failed on Windows before
2026-12-05, when the listeners stopped accepting at the first such failure.

| Listener | Once the pool is released |
|---|---|
| `An_endpoint_listening_over_TCP_whose_clients_reset_connections_waiting_to_be_accepted` | a client connecting after them is answered |
| `An_endpoint_registry_server_whose_clients_reset_connections_waiting_to_be_accepted` | a registry opened after them lists an address another announced |
