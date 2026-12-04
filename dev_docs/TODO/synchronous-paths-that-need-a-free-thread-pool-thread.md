# Synchronous paths that silently need a free thread-pool thread

Put in the backlog by Magnus 2026-11-24. Not started.

## Why

A synchronous call that, somewhere below it, waits for work on the thread pool stalls whenever every pool thread is
busy, and the busier the process, the longer. It shows as timeouts that come and go with load: the 2026-11-12 CI
starvation, and the memory image state store's deck flake of 2026-11-24.

The deck flake: forty units of work from `Task.Run`, queued on one deck, kept every pool thread blocked. The store's
PostgreSQL reads were synchronous commands of two statements, and Npgsql 9 sends the second statement, and flushes the
whole command, from the thread pool (`NpgsqlCommand.Write`, its `ConstrainedConcurrencyScheduler`). PostgreSQL received
nothing: `pg_stat_activity` showed the backends idle in `ClientRead` while the client threads waited in `recv`, for 1.6
to 30 seconds. Fixed in the store by one statement per command (df4d81e8d). The CI-flakiness skill has the fingerprint.

There are two kinds, and they need different defences:

- **Compze's own:** a synchronous member that blocks on an asynchronous one, with `.Wait()`, `.Result` or
  `GetAwaiter().GetResult()`. Visible in our code, and easy to write without noticing.
- **Inside a library's synchronous API,** as Npgsql's above. Invisible in our code: only running it under a starved pool
  shows it.
  - **And inside .NET's own sockets, on Linux, now and then** (seen 2026-11-25, measured 2026-12-03, topic
    `f524b819fa394b3895c9023481a26c01`): a synchronous read or write of a socket that has gone non-blocking, as a
    database connection's does once anything used it asynchronously, sometimes completes only once a thread-pool thread
    handles the socket's event: a race in .NET's emulation of synchronous calls. Most such calls need no pool thread.
    With every pool thread held, a provider connection that had run a command asynchronously ran 200 synchronous
    commands one after the other in each of CI's twelve Linux runs per database server: no stall in 2,400 per server in
    one CI run, one on PostgreSQL in the next. The tevent store's synchronous `GetForUpdate` showed it once on MySQL, and
    a document db read once on PostgreSQL. A connection used only synchronously never stalled. Windows' synchronous
    socket calls block for real, so it never shows there. The memory image state store's deck specification of
    2026-11-25 showed it worst: forty synchronous units of work blocked their pool threads waiting for one deck, and the
    one holding it waited 7–30 s (flake hunts 45522833144 and 45526777514). Keeping synchronous callers on connections of
    their own would avoid it, outside transactions that mix the two kinds of call: judged not worth building now.

## What there is, 2026-11-24

Fixed on main the same day by commit-as-the-decision (0c941e289 to dfc0a2e9d): the four schema managers'
`EnsureSchemaInitialized()`, which blocked on the asynchronous form and is synchronous now; the PostgreSQL tevent store's
two-statement insert; every PostgreSQL schema script, now a list of statements, each a command of its own; a deadlock
in `DbConnectionPool`, which opened a transaction's connection under the pool-wide lock; and Npgsql's own pool, whose
synchronous waiter needs a pool thread to be woken, which Compze's PostgreSQL connections no longer wait in.

Fixed 2026-12-03 on branch `tessaging-synchronous-calls` (topic `274330df508746019883f3673acaf4b2`): Tessaging's
synchronous remote calls, `IRemotableTypermediaNavigator.Post` and `Get` and `NavigationSpecification.NavigateOn`, which
need no pool thread now over named pipes and TCP, and over HTTP on an open connection. The design and what remains are
in `src/Compze.Tessaging/dev_docs/WIP/synchronous-remote-calls-without-the-thread-pool.md`. It also built the helper that
holds the pool, `EveryThreadPoolThreadHeld` in Compze.Tests.Infrastructure.

Fixed 2026-12-03 on branch `synchronous-publishing` (topics `475f0f43cf5e4d8a8340058093a45a76` and
`1072e44eed7d471b9258b1dda96f180d`): a synchronous call runs only handlers registered in their synchronous form, and
refuses an asynchronous one before any runs, in the local navigators, the publishers and the synchronous loopback of
`IRemotableTypermediaNavigator`. `Publish` writes an exactly-once tevent's outbox rows with synchronous commands, so
`TaggregateUnitOfWork.Dispatch` lost its bridge, and `IUnitOfWorkTommandSender` got a synchronous `Send`. The design, as
built, is `src/Compze.Tessaging/dev_docs/WIP/synchronous-calls-run-only-synchronous-handlers.md`.

Fixed 2026-12-04 on branch `synchronous-typermedia-connect` (topic `2170db22a9a5477bb7c9b4ceeb41ee65`): a process's first
reservation from a DbPool service. `TypermediaClient.Connect` connects a pure client with no pool thread over named pipes
and TCP; `NetworkEndpointRegistry`'s client side connects and converses with blocking calls on threads of its own; and the
DbPool service's client checks that the registry server answers with a blocking connect and connects with `Connect`.

Synchronous waits on a task in library code, outside tests, that remain:

- **The tessaging delivery streams,** `TessagingConnection.BestEffortDeliveryStream` and `.ExactlyOnceDeliveryStream`:
  seven. Not yet checked whether they run on threads of their own, where blocking costs no pool thread.
- **The DI containers' synchronous disposals:** covered by `container-disposal-of-async-only-components.md`.

And a synchronous wait for a taggregate (found 2026-11-26 by the helper async-local-navigators, measured on SQLite in
memory, on Windows): **a unit of work that awaits while it holds a memory image state store taggregate, with others
waiting for that taggregate, starves the pool.** The waiters block pool threads in `TaggregateUpdateLocks.Take`
(`SemaphoreSlim.Wait`), and the holder gets no pool thread to resume on. 128 at once failed 4 runs of 4 with 30 s
timeouts. `ILocalTypermediaNavigatorSession.Execute` has it, and so do remote typermedia tommand handlers. A
`GetForUpdateAsync` over `SemaphoreSlim.WaitAsync` fixed it in a spike: the same 128 finished in 1.4–3.7 s, with the
pool steady at 33 threads. The tevent store has the same hazard through the database's row lock, taken in a synchronous
read: reasoned from the code, not run. The findings and spikes are in `dev_docs/async-local-navigators.md` on branch
`async-local-navigators`, and building the fix is put to Magnus.

## Not `SyncOrAsync`

Compze once had `SyncOrAsync` (2020, first named `AsyncMode`): a flag passed down the database call chain, so that one
asynchronous implementation served both modes, with the synchronous ADO.NET calls at the bottom in sync mode, and
`SyncResult()` asserting each task complete instead of waiting on it. Magnus removed it 2024-11-27 (a4f585f73, "Get rid
of convoluted SyncFlex code that was causing strange errors"). It would cover only Compze's own kind: in sync mode it
calls the library's synchronous API, Npgsql's included. Its assertion would also fire, under contention only, wherever
something in the chain is truly asynchronous, such as the contended `SemaphoreSlim.WaitAsync` in `IAsyncLockCE`:
possibly the strange errors, which the commit doesn't describe.

## The task

1. **Done by the threading analyzers instead of a code policy** (`the-threading-analyzers-down-to-zero-warnings.md`):
   VSTHRD002 warns of every new synchronous wait on a task, and each existing one carries a same-line suppression with
   its reason, and a `todo:urgent` unless it is surely safe. The waits through `TaskCE.WaitUnwrappingException` and
   `ResultUnwrappingException`, which the analyzer can't see, have a `todo:urgent` at each call; a new call of them is
   not flagged.
2. **Done 2026-12-03: pool-held specifications for each synchronous surface and operation,** in the namespace
   `WithEveryThreadPoolThreadHeld` of Compze.Tests.Integration and of Compze.DbPool.Tests, whose `README.md` holds the
   checklist: each surface and operation on each persistence layer and OS, and each stall's cause and topic. A code
   policy keeps every such specification there. Each runs its call with `EveryThreadPoolThreadHeld`, whose timeout names
   the stack the call waited in.
3. **The fixes** of what the policy and the specifications find. Found 2026-12-03: the document db's PostgreSQL writes
   (fixed the same day, topic `0d90b1f6553f49d4ba45313bb623533c`), and the race in Linux's sockets above. Confirmed with
   their stacks: the topics `8b02c60da62a484099be31acc26b5128`, `475f0f43cf5e4d8a8340058093a45a76` and
   `1072e44eed7d471b9258b1dda96f180d`. Compze's PostgreSQL connections now refuse a synchronous command of more than one
   statement at once, naming it, wherever it is written.
