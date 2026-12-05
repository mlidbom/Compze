Measured 2026-12-03 11:41:34 to 11:53:14 UTC, 700 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 2010 | 2006 | 99 (99 + 0) | 98 | 2024 | 405 |
| MySQL | 1826 | not counted | 101 (100 + 1) | 88 | 0 | 296 |
| SQL Server | 1112 | not counted | 216 (215 + 1) | 215 | 0 | 287 |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 2010 | 272.3 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 12 | 132.1 |
| never in pg_stat_activity | 13 | 0.6 |
| autovacuum worker | 1 | 0.0 |
A process's kind is its backend_type in pg_stat_activity, read 114982 times, every 6.1 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 4579 processor-s, the workload's and the servers' included.
Server processes were read 71692 times, every 9.8 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
