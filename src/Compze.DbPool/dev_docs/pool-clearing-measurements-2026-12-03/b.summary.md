Measured 2026-12-03 10:27:30 to 10:37:00 UTC, 569 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 1474 | 1470 | 123 (123 + 0) | 123 | 1486 | 283 |
| MySQL | 2139 | not counted | 195 (189 + 6) | 179 | 0 | 310 |
| SQL Server | 1072 | not counted | 203 (203 + 0) | 202 | 0 | 288 |

The whole machine kept its processors busy for 3901 processor-s, the workload's and the servers' included.
Server processes were read 54825 times, every 10.4 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
