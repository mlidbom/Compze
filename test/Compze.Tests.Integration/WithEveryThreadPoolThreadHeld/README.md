# Specifications that hold every thread-pool thread

Each specification here runs one synchronous operation of a surface while every thread-pool thread of the process is held
(`EveryThreadPoolThreadHeld`, in Compze.Tests.Infrastructure). An operation that finishes needs no pool thread. One that
waits for one stalls whenever the pool is busy, as it is under load, and fails here at once: its timeout names the stack the
call waited in.

- **The list is complete by policy.** `EveryThreadPoolThreadHeldNamespacePolicy`, in Compze.Tests.CodePolicies, fails when
  a test project holds the pool outside its `WithEveryThreadPoolThreadHeld` namespace, or when a specification here doesn't.
- **One class per surface, one fact per operation.** A gap is a surface without a class, or an operation without a fact.
- **A stall not yet fixed is skipped, naming its topic.**
- **Run them:** `C-Test -Filter "FullyQualifiedName~WithEveryThreadPoolThreadHeld"`. Compze.DbPool.Tests has the DbPool's
  and the database providers' own, in its namespace of the same name.

## The checklist, 2026-12-03

Linux: CI, every DI container, three transports. Windows: CI for SQLite; threadripper for the servers, with the Microsoft
container and named pipes. "passes" means on both. SQLite covers SQLite in memory and in a file.

| Surface | Operation | SQLite | PostgreSQL | MySQL | SQL Server |
|---|---|---|---|---|---|
| `The_tevent_store`, on connections only synchronous calls have used | get for update and change, add, get, delete, read a history, stream the ids in creation order, stream every tevent | passes | passes | passes | passes |
| `The_tevent_store`, on a connection an asynchronous unit of work has used | the same | passes | Windows passes; Linux skipped, see below | the same | the same |
| `The_tevent_store_with_a_migration_that_replaces_a_stored_tevent` | persist the migrations | passes | passes | passes | passes |
| `The_document_db`, on connections only synchronous calls have used | get, get all, get those with given ids | passes | passes | passes | passes |
| | save, get for update and change, delete | passes | passes since 2026-12-03; stalled before | passes | passes |
| `The_document_db`, on a connection an asynchronous unit of work has used | the same | passes | Windows passes; Linux skipped, see below | the same | the same |
| `The_schema_creation_of_an_empty_domain_database` | the first unit of work, adding to the tevent store | passes | passes | passes | passes |
| | the first unit of work, saving to the document db | passes | passes since 2026-12-03; stalled before | passes | passes |
| `The_memory_image_state_store_kept_in_tables` | first load, creating the tables; first load and first read of the next memory image, taking the tables' lock | passes | passes | passes | passes |
| | get, bulk read, index lookup, add, get for update and change, delete, load again, write every taggregate anew | passes | passes | passes | passes |
| | dispose the memory image | passes | stalls, skipped | stalls, skipped | stalls, skipped |
| `The_interner` | intern a type, creating the tables; link a new spelling; get a type by its id; intern it again | passes | passes | passes | passes |
| `The_local_typermedia_navigators`, with synchronous handlers | the session's and the independent navigator's tuery and tommand | passes | passes | passes | passes |
| `The_local_typermedia_navigators`, with handlers registered in their asynchronous forms, which await | the same, each refused at once | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_tevent_publishers`, with a synchronous participation handler | publish through the unit of work's and the independent publisher | passes | passes | passes | passes |
| `The_tevent_publishers`, with a participation handler registered in its asynchronous form, which awaits | the same, each refused at once | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_publishing_of_a_taggregates_exactly_once_tevents` | a unit of work adds a taggregate whose tevent is exactly-once | passes | passes since 2026-12-03; stalled before | the same | the same |
| `The_remotable_typermedia_navigator_calling_another_process` | get, post with and without a result, navigate, a deadline passing, a cancel | passes | passes | passes | passes |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint`, with synchronous handlers | get, post with and without a result, a deadline passing, a cancel | passes since 2026-12-03; stalled before | the same | the same | the same |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint`, with handlers registered in their asynchronous forms | get, post with and without a result, each refused at once | passes since 2026-12-03; stalled before | the same | the same | the same |

## The stalls and their causes

The stack each timeout named, and the topic each skip names:

- **Document db writes on PostgreSQL**, fixed 2026-12-03 in Compze.DocumentDb.PostgreSql: each write was one command of two
  statements, whose second Npgsql sends from the thread pool. Compze's PostgreSQL connections now refuse such a synchronous
  command at once, naming it. Topic `0d90b1f6553f49d4ba45313bb623533c`.
- **Disposing a memory image kept in tables:** `DatabaseProcessLockSession.Dispose` waits for the keepalive loop of the
  tables' lock, which ends on a pool thread. Topic `8b02c60da62a484099be31acc26b5128`.
- **Handlers that await, called synchronously,** fixed 2026-12-03 in Compze.Tessaging: `LocalTypermediaNavigatorSession.Execute`
  and `UnitOfWorkTeventPublisher.Publish` waited for the handler's task, and a synchronous `Get` or `Post` of a type the
  endpoint serves itself waited for the asynchronous loopback. A synchronous call now runs only handlers registered in their
  synchronous form, on the calling thread, and refuses one registered asynchronously at once, before any handler runs. Topic
  `475f0f43cf5e4d8a8340058093a45a76`.
- **A taggregate's exactly-once tevent in a synchronous unit of work,** fixed 2026-12-03 in Compze.Tessaging and
  Compze.Teventive: `TaggregateUnitOfWork.Dispatch` waited for the asynchronous publish to the outbox. The synchronous
  `Publish` now writes the outbox with synchronous commands. Topic `1072e44eed7d471b9258b1dda96f180d`.
- **Linux only, connections used asynchronously:** a synchronous call on such a socket now and then waits for a free pool
  thread, a race in .NET's socket emulation (`TheLinuxSocketRace`). Once in a few thousand round trips in CI. A server
  connection used only synchronously is emulated on Linux too: Npgsql connects with its socket non-blocking, and SqlClient's
  managed network layer reads synchronously over asynchronous reads. DbPool's two hundred synchronous commands on such a
  connection stalled on 2026-12-04, on PostgreSQL and on SQL Server, and are skipped on Linux. The server rows here that say
  "passes" on connections only synchronous calls have used make far fewer round trips, and can stall as rarely on Linux. Topic
  `f524b819fa394b3895c9023481a26c01`.

Where each stall was seen before it was skipped or fixed: the disposal and the exactly-once publishing in CI on Linux, the
handlers that await on Windows with SQLite in memory. Their causes are in Compze's code, so they stall on either OS. The race
is Linux's alone.
