# Specifications that exhaust the thread pool

Each specification here runs one synchronous operation of a surface while the thread pool of the process is exhausted: every
worker thread occupied, and none to be added (`Testing.ExhaustedThreadPool`, in
[Compze.Threading.Testing](https://github.com/mlidbom/Compze.Threading/blob/main/src/Compze.Threading.Testing/README.md#exhaustedthreadpool)). An
operation that finishes needs no pool thread. One that waits for one stalls whenever the pool is busy, as it is under load, and
fails here every time.

They run it with `ExhaustedThreadPool.RunWithTimeoutDump`, an extension in `Threading.ExhaustedThreadPoolBX`, in Compze.Tests.Infrastructure.
It adds two things to `ExhaustedThreadPool.Run`: the timeout names the stack the call waited in, read from a dump, and on
Linux it requires the setting for database servers described below.

- **The list is complete by policy.** `CodePolicies.ExhaustedThreadPoolNamespacePolicy`, in Compze.Tests.CodePolicies, fails when
  a test project exhausts the pool outside its `WithAnExhaustedThreadPool` namespace, or when a specification here doesn't.
- **One class per surface, one fact per operation.** A gap is a surface without a class, or an operation without a fact.
- **A stall not yet fixed is skipped, naming its topic.**
- **Run them** with `C-Test -Filter "FullyQualifiedName~.WithAnExhaustedThreadPool."`. The
  specifications for the database providers' own connections belong to Compze.DbPool.

On Linux with PostgreSQL, MySQL or SQL Server, start the filtered test run with
`DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1` in its environment. CI runs them in a test process of their own
with that setting. The ordinary test processes and the DbPool service use the runtime default.

## The checklist, 2026-12-04

At the time of this checklist, Linux CI covered every DI container and all three transports. Windows CI covered
SQLite and threadripper covered the servers. “passes” meant both operating systems. SQLite included memory and files.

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
| | reject synchronous disposal of the memory image | — | covered | covered | covered |
| `The_interner` | intern a type, creating the tables; link a new spelling; get a type by its id; intern it again | passes | passes | passes | passes |
| `The_publishing_of_a_taggregates_exactly_once_tevents` | a unit of work adds a taggregate whose tevent is exactly-once | passes | passes since 2026-12-03; stalled before | the same | the same |

## The stalls and their causes

The stack each timeout named, and the topic each skip names:

- **Document db writes on PostgreSQL**, fixed 2026-12-03 in Compze.DocumentDb.PostgreSql: each write was one command of two
  statements, whose second Npgsql sends from the thread pool. Compze's PostgreSQL connections now reject such a synchronous
  command at once, naming it.
  [Regression from today's release: synchronous document-db writes on PostgreSQL need a free pool thread](cloyt:topic?id=0d90b1f6553f49d4ba45313bb623533c).
- **Disposing a memory image stored in tables** used to wait for the keepalive loop on a pool thread.
  The store now rejects synchronous disposal immediately. The container awaits the loop on asynchronous disposal.
  [Synchronous Dispose that waits for asynchronous teardown: do the 2026-11-14 decision now](cloyt:topic?id=8b02c60da62a484099be31acc26b5128).
- **A taggregate's exactly-once tevent in a synchronous unit of work,** fixed 2026-12-03 in Compze.Tessaging and
  Compze.Teventive: `TaggregateUnitOfWork.Dispatch` waited for the asynchronous publish to the outbox. The synchronous
  `Publish` now writes the outbox with synchronous commands.
  [A taggregate's exactly-once tevents: publish them without waiting on asynchronous work](cloyt:topic?id=1072e44eed7d471b9258b1dda96f180d).
- **Linux database sockets.** With the runtime default, a synchronous call on a server connection can wait for a worker
  to receive its reply. CI observed this even on connections used only synchronously. Inline socket completions let the
  socket event thread wake the caller. The [Linux socket investigation](../../../dev_docs/synchronous-database-sockets-on-linux.md)
  records the driver behavior and the experiments.
  [Linux: a synchronous database call after asynchronous use of its connection rarely needs a pool thread](cloyt:topic?id=f524b819fa394b3895c9023481a26c01).

Where each stall was seen before it was skipped or fixed: the disposal and the exactly-once publishing in CI on Linux, the
handlers that await on Windows with SQLite in memory. Their causes are in Compze's code, so they stall on either OS. The race
is Linux's alone.
