The tooling's gate (`src/assert-the-specifications-pass.ps1 -Everything`) at its main 55d5f3a56, alone on threadripper, with Compze.DbPool.Service 0.2.2-alpha installed there and the tooling on Compze.DbPool 0.8.0-alpha, Compze.DbPool.ServiceClient 0.2.2-alpha, Compze.DbPool.PostgreSql 0.6.4-alpha and Compze.DbPool.MicrosoftSql 0.6.3-alpha: before dbpool-service's release of pooled service connections and borrower-side pruning.

The gate's load: 6 764 processor-s, and 906 s on the clock from its turn: stamp checks 30, wait for the turn 0, bookkeeping 2, build 375, specifications but Cloyd's 3 798, Cloyd's runner 2 558.

Measured 2026-12-04 12:19:22 to 12:34:44 UTC, 922 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 2027 | 1937 | 74 (71 + 3) | 71 | 2066 | 445 |
| MySQL | 0 | not counted | 1 (1 + 0) | 0 | 0 | 6 |
| SQL Server | 19375 | not counted | 152 (124 + 28) | 133 | 0 | 8302 |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 2049 | 318.4 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 13 | 125.5 |
| autovacuum worker | 12 | 0.9 |
| parallel worker | 4 | 0.5 |
| never in pg_stat_activity | 1 | 0.1 |
A process's kind is its backend_type in pg_stat_activity, read 144923 times, every 6.4 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 19877 processor-s, the workload's and the servers' included.
Server processes were read 86073 times, every 10.7 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
