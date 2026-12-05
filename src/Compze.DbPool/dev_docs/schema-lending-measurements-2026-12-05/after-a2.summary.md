Measured 2026-12-05 00:15:05 to 00:28:25 UTC, 800 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |
|---|---:|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 4793 | 4446 | 49 (45 + 4) | 45 | 4978 | 676 | 883 MB of WAL |
| MySQL | 4279 | not counted | 95 (26 + 69) | 72 | 0 | 465 | 301598 fsyncs |
| SQL Server | 3611 | not counted | 47 (46 + 1) | 35 | 0 | 1098 | 58062 log flushes |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 4898 | 546.1 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 13 | 126.2 |
| never in pg_stat_activity | 51 | 2.4 |
| autovacuum worker | 29 | 1.5 |
A process's kind is its backend_type in pg_stat_activity, read 130479 times, every 6.1 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 6091 processor-s, the workload's and the servers' included.
Server processes were read 81253 times, every 9.8 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.
