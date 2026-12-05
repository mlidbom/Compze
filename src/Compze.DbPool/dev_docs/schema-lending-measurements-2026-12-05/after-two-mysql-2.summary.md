Measured 2026-12-05 01:19:48 to 01:24:21 UTC, 273 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |
|---|---:|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 0 | 0 | 3 (3 + 0) | 0 | 0 | 21 | 0 MB of WAL |
| MySQL | 11393 | not counted | 177 (131 + 46) | 0 | 0 | 284 | 115354 fsyncs |
| SQL Server | 0 | not counted | 17 (17 + 0) | 0 | 0 | 9 | 27 log flushes |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| running before the workload: the postmaster, its background processes, the measurement's own connections | 14 | 20.5 |
A process's kind is its backend_type in pg_stat_activity, read 44236 times, every 6.2 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 3844 processor-s, the workload's and the servers' included.
Server processes were read 24644 times, every 11.1 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.
