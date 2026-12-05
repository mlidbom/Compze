Measured 2026-12-03 10:50:55 to 11:01:32 UTC, 637 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 2803 | 2802 | 55 (53 + 2) | 52 | 2817 | 413 |
| MySQL | 2960 | not counted | 61 (59 + 2) | 50 | 0 | 312 |
| SQL Server | 2883 | not counted | 51 (44 + 7) | 50 | 0 | 294 |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 2804 | 315.6 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 12 | 97.2 |
| never in pg_stat_activity | 12 | 0.5 |
| autovacuum worker | 1 | 0.1 |
A process's kind is its backend_type in pg_stat_activity, read 105609 times, every 6.0 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 4331 processor-s, the workload's and the servers' included.
Server processes were read 65807 times, every 9.7 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
