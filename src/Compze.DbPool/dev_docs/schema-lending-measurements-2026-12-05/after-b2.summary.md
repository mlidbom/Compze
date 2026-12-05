Measured 2026-12-05 00:28:50 to 00:35:20 UTC, 390 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |
|---|---:|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 5683 | 0 | 51 (46 + 5) | 0 | 5868 | 686 | 297 MB of WAL |
| MySQL | 5729 | not counted | 93 (91 + 2) | 0 | 0 | 153 | 79018 fsyncs |
| SQL Server | 3520 | not counted | 64 (63 + 1) | 0 | 0 | 176 | 26666 log flushes |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 5789 | 598.4 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 15 | 83.0 |
| never in pg_stat_activity | 48 | 2.7 |
| autovacuum worker | 31 | 1.8 |
A process's kind is its backend_type in pg_stat_activity, read 62723 times, every 6.2 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 4284 processor-s, the workload's and the servers' included.
Server processes were read 37978 times, every 10.3 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.
