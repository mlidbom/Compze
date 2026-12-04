Measured 2026-12-03 09:50:37 to 10:00:23 UTC, 586 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 2832 | 2831 | 44 (44 + 0) | 44 | 6007 | 556 |
| MySQL | 2930 | not counted | 56 (52 + 4) | 44 | 0 | 310 |
| SQL Server | 2879 | not counted | 55 (55 + 0) | 54 | 0 | 297 |

The whole machine kept its processors busy for 4097 processor-s, the workload's and the servers' included.
Server processes were read 60103 times, every 9.8 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
