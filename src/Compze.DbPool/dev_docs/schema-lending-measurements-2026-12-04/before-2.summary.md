Measured 2026-12-04 17:39:21 to 17:51:51 UTC, 751 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | -1873 | -2190 | 51 (48 + 3) | 46 | 4625 | 636 |
| MySQL | 3613 | not counted | 63 (55 + 8) | 52 | 0 | 373 |
| SQL Server | 3362 | not counted | 71 (71 + 0) | 63 | 0 | 1090 |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 4564 | 504.5 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 13 | 128.2 |
| never in pg_stat_activity | 40 | 2.0 |
| autovacuum worker | 21 | 1.1 |
A process's kind is its backend_type in pg_stat_activity, read 119964 times, every 6.3 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 5968 processor-s, the workload's and the servers' included.
Server processes were read 77729 times, every 9.7 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
