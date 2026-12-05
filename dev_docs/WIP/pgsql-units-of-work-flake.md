# The PostgreSQL units-of-work specification that failed about 2% of runs

Paused on 2026-12-05 for DbPool's extraction (compze-owner-rep, from Magnus on topic `66e36fa0ba6d425c96dd616826274958`).
Topic of the hunt: `42c83298da54490b8fff354610d26d20`. Branch: `pgsql-tevent-store-flake`. **Re-check everything below
against the code after the extraction before acting on it.**

## Likely cause

The Linux socket race already accepted on topic `f524b819fa394b3895c9023481a26c01`, in a specification that escaped the
arrangement made for it.

- **The race:** on Linux, .NET emulates a synchronous read on a non-blocking socket, and Npgsql leaves every socket
  non-blocking. When the reply arrives before the reader is queued, the epoll thread hands its wake-up to the thread pool
  instead of waking the reader itself. .NET's own comment on `HandleSyncEventsSpeculatively` says so:
  [SocketAsyncContext.Unix.cs](https://github.com/dotnet/runtime/blob/release/11.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketAsyncContext.Unix.cs).
  See [the Linux socket investigation](../synchronous-database-sockets-on-linux.md).
- **The arrangement:** specifications that hold every thread-pool thread live in a `WithEveryThreadPoolThreadHeld`
  namespace, and CI runs them with `DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1`.
- **Why this one escaped:** `Given_a_tevent_store_that_more_units_of_work_than_the_thread_pool_has_threads_add_users_to_at_once`
  held every pool thread by starting 128 blocking units of work on the pool, not through `EveryThreadPoolThreadHeld`. So
  `EveryThreadPoolThreadHeldNamespacePolicy` didn't see it, and CI ran it with the default sockets.
- **Why the stall lasted 15 s:** every unit of work waited for one holder of a startup resource, the schema creation's
  `RunOnce` or one of the type-id interner's two connections. The holder's read waited for its wake-up, a work item in the
  pool's global queue behind the units of work not yet started. The pool added a thread now and then; each new thread took
  another unit of work, which waited too. The connection timeout, 15 s, ended it.

## Evidence

| Hunt | Code | What | Failed |
|---|---|---|---|
| [47472122051](https://github.com/mlidbom/Compze/actions/runs/47472122051) | 1924fd10e | the specification, default sockets | 3 of 160 |
| [47472117166](https://github.com/mlidbom/Compze/actions/runs/47472117166) | 1924fd10e with the monitor fix | the same | 4 of 160 |
| [47477678132](https://github.com/mlidbom/Compze/actions/runs/47477678132) | main 852e93753 | the same, inline socket completions | 0 of 320, slowest 1.6 s |
| [47477720536](https://github.com/mlidbom/Compze/actions/runs/47477720536) | main 852e93753 | the same, default sockets, a dump at 8 s | 0 of 240, slowest 2.5 s |
| [47478147619](https://github.com/mlidbom/Compze/actions/runs/47478147619) | main 852e93753 | the moved specification, 128 units of work, every pool thread held, inline completions | 19 of 320, all "53300: sorry, too many clients already" |

- **The seven failures on 1924fd10e, two kinds:**
  - **Four:** a unit of work waited 15 s for one of the interner's two connections, in
    `PgSqlTypeIdInternerPersistence.LoadAll`. The test took 30 s.
  - **Three:** Npgsql's "Timeout during reading attempt" after 15 s, in a synchronous `Open`'s SASL authentication,
    during the schema creation, which every other unit of work waited for in `RunOnce`.
- **PostgreSQL logged no lock wait and no statement over a second** in any of them: the database wasn't what waited.
- **Current main didn't reproduce it,** 0 of 240 with the default sockets. Schema lending reached main after 1924fd10e:
  the pool now sets the schema up, so the specification no longer creates it, which was the wait in three of the seven.
  So the switch-on hunt's 0 of 320 doesn't prove the cause on current main by itself.
- **The moved specification never waited for a pool thread** in 320 runs. With every unit of work on a thread of its
  own, 128 ran truly at once for the first time, and PostgreSQL refused connections past its default of a hundred. On the
  pool they never had: the pool ran a few at a time. The specification now runs 64.
- **On Windows, against threadripper's servers,** the 64-unit specification passed on PostgreSQL, SQL Server, MySQL,
  SQLite in memory and SQLite in a file, one run each, with the Microsoft container. `EveryThreadPoolThreadHeldNamespacePolicy`
  passes.

## Ruled out

- **A wait in the database:** see above.
- **The monitor's lost wake-up**, which monitor-cancellation-flake fixed: 4 of 160 with that fix, 3 of 160 without.

## Not proven

- **What held the interner's two connections** in the four failures of the first kind. By elimination it was a read on
  a socket: PostgreSQL logged no wait, and the interner's code between its commands doesn't block. No dump shows it.
- **Whether the first kind still happens on current main.** 0 of 240 puts it below about 1.2% at 95% confidence.

## On the branch

- `01724036e`: the specification moves into `Compze.Tests.Integration.WithEveryThreadPoolThreadHeld`, holding every pool
  thread through `EveryThreadPoolThreadHeld`, its units of work each on a thread of its own.
- `317e2cf20`: 64 units of work instead of 128, and its name says so:
  `The_tevent_store_none_has_used_that_sixty_four_units_of_work_add_users_to_at_once`.
- `4ced3f65e`: `TypeIdInterner.EnsureLoaded`'s comment said a concurrent first caller loads at most once more. Every
  caller that arrives before the first load finishes loads, through the interner's two connections. A `performance:`
  comment says what would do instead. The comment is the package's only change: acknowledge it as shipping nothing
  (`C-Acknowledge-UnreleasedChanges`) or release it with the next change.

## Next experiments, one hunt at a time

1. **The fix:** local branch `flake-hunt/pgsql-sixty-four-units-of-work`, tip `dcc8d211d`: the 64-unit specification
   with inline completions, 304 runs on PostgreSQL. Expected: 0. Rebase it on the branch first.
2. **The mechanism:** local branch `flake-hunt/units-of-work-starvation-base-dump`, tip `1d0454e5b`: 1924fd10e with the
   dump at 8 s, default sockets, 240 runs, and the dump analysis listing the pool's queued work items. Expected: about five
   dumps, each with a reader in `SocketAsyncContext.PerformSyncOperation`, the epoll thread idle, and the socket's work
   item queued behind the units of work.
3. **Before merging:** a CI run of the branch (`gh workflow run ci.yml --ref pgsql-tevent-store-flake`), for Linux's MySQL,
   SQL Server and SQLite. Then the row of the specification in `test/Compze.Tests.Integration/WithEveryThreadPoolThreadHeld/README.md`.

Both hunt branches are local only: pushing a `flake-hunt/` branch starts its hunt.

## Noticed, not acted on

- **A sibling, maybe:** `Given_a_separate_process_hosting_a_typermedia_endpoint_discovered_through_a_shared_interprocess_registry`'s
  `when_four_times_as_many_synchronous_tueries_as_the_thread_pool_has_threads_are_made_from_it_at_once` holds every pool
  thread the same way, outside the namespace, over sockets.
- **The namespace policy can't see** a specification that holds every pool thread by starting more blocking work on the
  pool than it has threads.
- **PostgreSQL's connection limit:** Npgsql's default pool, a hundred, plus the interner's two, can exceed PostgreSQL's
  default `max_connections`, a hundred, under full load.
- **C-Test `-NoBuild -Filter`** in a worktree whose other test projects aren't built reports its run failed, with no test
  failed.
