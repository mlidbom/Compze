# Synchronous database calls on Linux with every thread-pool worker held

**Recommendation.** Retain the runtime default for general applications. Document `DOTNET_SYSTEM_NET_SOCKETS_INLINE_COMPLETIONS=1` as a Linux startup option for hosts that need synchronous database I/O to finish with all workers held and can prevent blocking work from running on socket event threads. In CI, move the Linux server pool-held specifications to dedicated test processes with that setting, release the event thread in the raw-provider fixture, and lift the socket skips there. Ordinary integration tests retain the runtime default. The default still allows an emulated synchronous socket read to wait for a worker.

## What CI found on .NET 11.0.0

Two four-CPU x64 Linux runners per provider and setting ran eight repetitions with all four DI containers. Each direct-provider case used a fresh, unpooled physical connection and checked 200 synchronous commands with every worker held. Store cases exercised Compze after an asynchronous unit of work. The workflow checked case counts and rejected skips. Only the test clients received the setting. [Paired flake hunt and TRX results](https://github.com/mlidbom/Compze/actions/runs/47254129163)

| Provider | Default, stalls in 64 synchronous-only batches | Default, stalls in 64 batches after async | Default, stalls in 832 store cases | Inline completions, same plan |
|---|---:|---:|---:|---|
| PostgreSQL | 0 | 1 | 3 | Both runners hung in the first repetition |
| MySQL | 0 | 1 | 3 | Both runners hung in the first repetition |
| SQL Server | 0 | 1 | 0 | All 25,600 commands and 832 store cases passed |

All nine control stalls reached `SocketAsyncContext.PerformSyncOperation` and finished 1–63 ms after the workers were released. Earlier CI caught the synchronous-only case on PostgreSQL and SQL Server, and an ordinary synchronous MySQL unit of work in `BeginTransaction` during exactly-once publication. The physical connection's prior use in the publication case is unknown. [PostgreSQL](https://github.com/mlidbom/Compze/actions/runs/47237308248/job/144720119129) · [SQL Server](https://github.com/mlidbom/Compze/actions/runs/47249240259/job/144760542850) · [MySQL publication](https://github.com/mlidbom/Compze/actions/runs/47252388182/job/144771294795)

**The switch exposed a second wait.** Both hang dumps show xUnit entering the blocking test body inline after raw asynchronous ADO.NET setup, on the very socket event thread its dedicated query thread needs. The other event threads cannot service that socket. In separate processes, PostgreSQL and MySQL each passed 12,800 direct synchronous-only commands and all 832 Compze store cases with the switch. [PostgreSQL dump](https://github.com/mlidbom/Compze/actions/runs/47255070025/job/144780160164) · [MySQL dump](https://github.com/mlidbom/Compze/actions/runs/47255070025/job/144780159740) · [Isolated case results](https://github.com/mlidbom/Compze/actions/runs/47255070025)

**With the event thread free, all 4,320 cases passed.** The raw-provider test used `await Task.Run` to enter `EveryThreadPoolThreadHeld.Run`, which Compze.Threading.Testing's `ExhaustedThreadPool.Run` has replaced since, from a worker. The same dedicated thread still ran the synchronous commands while every worker was held. Across two runners per provider and 12 repetitions this gave **19,200 commands per provider per connection history** (115,200 total) and 3,744 store cases. [Fixture change](https://github.com/mlidbom/Compze/commit/021e717f1cbabb496b1ad4ed48bcf176864f6c2d) · [Six passing jobs](https://github.com/mlidbom/Compze/actions/runs/47255749282)

The complete TCP pool-held suites then passed 900 cases across the three servers. Twelve cases retained their existing, unrelated memory-image disposal skip. The newly reported MySQL exactly-once publication also passed 64 additional cases, including 16 on the original DryIoc/TCP combination. [Full suites and publication repetitions](https://github.com/mlidbom/Compze/actions/runs/47255960364)

## Why the switch works

On a non-blocking descriptor, a synchronous read that would block queues a waiter. By default the epoll thread signals an already visible synchronous waiter directly. Readiness arriving before the queue advertises its reader can go to a worker instead. That ordering explains the intermittent dependency. With inline completions the epoll thread signals the reader itself or records readiness so the reader retries before sleeping. [Event dispatch](https://github.com/dotnet/runtime/blob/v11.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketAsyncEngine.Unix.cs#L262-L309) · [Registration and retry](https://github.com/dotnet/runtime/blob/v11.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketAsyncContext.Unix.cs#L835-L886) · [Queue processing](https://github.com/dotnet/runtime/blob/v11.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketAsyncContext.Unix.cs#L949-L1009)

## A specification that held every worker outside the namespace

`Given_a_tevent_store_that_more_units_of_work_than_the_thread_pool_has_threads_add_users_to_at_once` held every worker by
starting 128 blocking units of work with `Task.Run`, so the namespace policy didn't see it, and CI ran it with the default.
It failed about one run in fifty on PostgreSQL (topic `42c83298da54490b8fff354610d26d20`): 7 of 320 runs in flake hunts
[47472122051](https://github.com/mlidbom/Compze/actions/runs/47472122051) and
[47472117166](https://github.com/mlidbom/Compze/actions/runs/47472117166), with PostgreSQL logging nothing slow.

**Why one late reply cost 15 s:** every unit of work waited for one holder of a startup resource, the schema creation's
`RunOnce` or one of the type-id interner's two connections. A dump ([hunt 47513053549](https://github.com/mlidbom/Compze/actions/runs/47513053549),
1 failure in 240 runs) shows the holder in `SocketAsyncContext.PerformSyncOperation` inside Npgsql's `Open`. The event
thread is idle, and all 14 workers are busy at 0% processor. The reader's wake-up, a `SocketAsyncEngine+SocketIOEvent`,
sits in the pool's global queue behind 114 units of work in its high-priority queue. Each thread the pool added took
another unit of work, which waited too, until the connection timed out.

**Moved into the namespace,** as `The_tevent_store_none_has_used_that_sixty_four_units_of_work_add_users_to_at_once`: the
units of work each on a thread of its own, with every worker held. It passed all 304 runs of
[hunt 47512241568](https://github.com/mlidbom/Compze/actions/runs/47512241568), on PostgreSQL with both containers. 128
units of work truly at once exceeded PostgreSQL's default of a hundred connections
([hunt 47478147619](https://github.com/mlidbom/Compze/actions/runs/47478147619): 19 of 320 refused, none waiting for a
worker), so it runs 64.

**Schema lending made the old specification rarer:** with the pool setting the schema up, the specification no longer
creates it. Main at 852e93753 passed 240 runs of it with the default sockets.

## Can Compze avoid emulation?

- **Npgsql 9.0.4** opens even a synchronous connection non-blocking, including with unlimited timeout or a Unix-domain socket. Restoring `Socket.Blocking` leaves the native descriptor non-blocking. A synchronous-only pool cannot change this. Npgsql 11 retains the same connect path. [Npgsql 9](https://github.com/npgsql/npgsql/blob/v9.0.4/src/Npgsql/Internal/NpgsqlConnector.cs#L1040-L1091) · [.NET's setter](https://github.com/dotnet/runtime/blob/v11.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SafeSocketHandle.Unix.cs#L123-L165) · [Npgsql 11](https://github.com/npgsql/npgsql/blob/v11.0.0/src/Npgsql/Internal/NpgsqlConnector.cs#L1269-L1300)
- **SqlClient 6.1.3** uses managed SNI on Unix. In the recorded stack, `ReadSyncOverAsync` reaches `Socket.Receive` through synchronous reads. A finite connect timeout makes the descriptor non-blocking. An infinite timeout avoids that transition only on the sequential connect path, loses the deadline and leaves later asynchronous I/O exposed. SqlClient 8 retains that connect path. [6.1.3 connect](https://github.com/dotnet/SqlClient/blob/v6.1.3/src/Microsoft.Data.SqlClient/src/Microsoft/Data/SqlClient/ManagedSni/SniTcpHandle.netcore.cs#L369-L474) · [Unix SNI selection](https://github.com/dotnet/SqlClient/blob/v6.1.3/src/Microsoft.Data.SqlClient/src/Microsoft/Data/SqlClient/TdsParserStateObjectFactory.Unix.cs#L9-L28) · [8.0.0 connect](https://github.com/dotnet/SqlClient/blob/v8.0.0/src/Microsoft.Data.SqlClient/src/Microsoft/Data/SqlClient/ManagedSni/SniTcpHandle.netcore.cs#L382-L404)
- **MySqlConnector 2.6.1** opens fresh synchronous TCP connections with `TcpClient.Connect` and uses synchronous TLS authentication. Its synchronous command reads through `Socket.Receive` or `Stream.Read`. A physical connection reused after asynchronous I/O can still hit emulation, including under TLS. `Force Synchronous` makes asynchronous calls block too. Separate pools cannot cover a transaction that mixes both forms. [Connect](https://github.com/mysql-net/MySqlConnector/blob/2.6.1/src/MySqlConnector/Core/ServerSession.cs#L1360-L1393) · [TLS](https://github.com/mysql-net/MySqlConnector/blob/2.6.1/src/MySqlConnector/Core/ServerSession.cs#L1845-L1868) · [MySQL TLS stack](https://github.com/mlidbom/Compze/actions/runs/47175716235/job/144501054262) · [Driver option](https://github.com/mysql-net/MySqlConnector/blob/2.6.1/src/MySqlConnector/MySqlConnectionStringBuilder.cs#L583-L595)

## Cost to asynchronous code

This is a process-wide startup setting. The per-socket override is internal. An eligible continuation can save a dispatch, but blocking or CPU-heavy work delays every socket on that event thread. Waiting for one of those sockets can deadlock, as the dumps show. On the four-CPU x64 runners the default changes from one event thread to four. [Microsoft's guidance](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/networking#socket-inline-completions) · [Event thread count](https://github.com/dotnet/runtime/blob/v11.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/SocketAsyncEngine.Unix.cs#L49-L82) · [Per-socket override](https://github.com/dotnet/runtime/blob/v11.0.0/src/libraries/System.Net.Sockets/src/System/Net/Sockets/Socket.Unix.cs#L34-L38)

Compze's `caf()` moves a suspended Compze continuation back to the pool when it completes on an event thread. Ordinary awaits in drivers and application code can still resume there. A Compze .NET 11 microbenchmark on Ryzen measured 494 ns for the off-pool continuation path versus 103–110 ns on a worker. That measures one continuation. Application throughput and tail latency under the switch need a representative workload. [Tasks.ConfigureAwaitBX measurements](https://github.com/mlidbom/Compze.Threading/blob/main/src/Compze.Threading/Tasks/ConfigureAwaitBX.cs)
