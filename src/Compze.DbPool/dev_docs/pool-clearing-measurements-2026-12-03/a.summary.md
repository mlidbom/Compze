Measured 2026-12-03 10:13:04 to 10:25:46 UTC, 762 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 2805 | 2801 | 39 (38 + 1) | 38 | 4844 | 545 |
| MySQL | 2974 | not counted | 53 (39 + 14) | 39 | 0 | 296 |
| SQL Server | 2883 | not counted | 41 (41 + 0) | 40 | 0 | 278 |

The whole machine kept its processors busy for 4154 processor-s, the workload's and the servers' included.
Server processes were read 80575 times, every 9.5 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
