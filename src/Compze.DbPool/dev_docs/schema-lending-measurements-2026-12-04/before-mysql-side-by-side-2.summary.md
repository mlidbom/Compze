Measured 2026-12-04 18:32:40 to 18:48:30 UTC, 950 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |
|---|---:|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 0 | 0 | 2 (2 + 0) | 0 | 0 | 56 | 0 MB of WAL |
| MySQL | 8455 | not counted | 187 (111 + 76) | 136 | 0 | 874 | 507603 fsyncs |
| SQL Server | 1 | not counted | 8 (8 + 0) | 0 | 0 | 24 | 2538 log flushes |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| running before the workload: the postmaster, its background processes, the measurement's own connections | 13 | 55.7 |
A process's kind is its backend_type in pg_stat_activity, read 158490 times, every 6.0 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 4808 processor-s, the workload's and the servers' included.
Server processes were read 100659 times, every 9.4 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.
