Measured 2026-12-03 10:39:10 to 10:49:05 UTC, 595 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 1929 | 1924 | 78 (75 + 3) | 77 | 1947 | 318 |
| MySQL | 1793 | not counted | 82 (80 + 2) | 71 | 0 | 297 |
| SQL Server | 1077 | not counted | 209 (209 + 0) | 208 | 0 | 281 |

The whole machine kept its processors busy for 3724 processor-s, the workload's and the servers' included.
Server processes were read 60913 times, every 9.8 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
