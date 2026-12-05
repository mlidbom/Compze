Measured 2026-12-04 17:51:53 to 18:08:03 UTC, 970 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 0 | 0 | 2 (2 + 0) | 0 | 0 | 59 |
| MySQL | 8537 | not counted | 175 (162 + 13) | 127 | 0 | 844 |
| SQL Server | 2 | not counted | 8 (8 + 0) | 0 | 0 | 25 |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| running before the workload: the postmaster, its background processes, the measurement's own connections | 13 | 59.1 |
A process's kind is its backend_type in pg_stat_activity, read 162058 times, every 6.0 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 4849 processor-s, the workload's and the servers' included.
Server processes were read 102676 times, every 9.5 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
