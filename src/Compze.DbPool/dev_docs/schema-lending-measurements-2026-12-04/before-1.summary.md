Measured 2026-12-04 17:27:17 to 17:39:19 UTC, 723 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 4599 | 4194 | 49 (47 + 2) | 42 | 4703 | 637 |
| MySQL | 3603 | not counted | 63 (54 + 9) | 48 | 0 | 378 |
| SQL Server | 3349 | not counted | 67 (63 + 4) | 56 | 0 | 1095 |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 4643 | 508.3 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 13 | 125.4 |
| never in pg_stat_activity | 40 | 1.9 |
| autovacuum worker | 20 | 1.1 |
A process's kind is its backend_type in pg_stat_activity, read 116324 times, every 6.2 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 5948 processor-s, the workload's and the servers' included.
Server processes were read 74343 times, every 9.7 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
