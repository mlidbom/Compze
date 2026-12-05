Measured 2026-12-04 18:20:51 to 18:32:39 UTC, 708 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |
|---|---:|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 4564 | 4186 | 49 (48 + 1) | 41 | 4669 | 623 | 863 MB of WAL |
| MySQL | 3615 | not counted | 80 (39 + 41) | 59 | 0 | 385 | 274161 fsyncs |
| SQL Server | 3366 | not counted | 63 (62 + 1) | 54 | 0 | 1092 | 52142 log flushes |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 4610 | 496.8 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 13 | 123.1 |
| never in pg_stat_activity | 39 | 1.9 |
| autovacuum worker | 20 | 1.0 |
A process's kind is its backend_type in pg_stat_activity, read 114273 times, every 6.2 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 5602 processor-s, the workload's and the servers' included.
Server processes were read 72875 times, every 9.7 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.
