Measured 2026-12-05 00:07:36 to 00:14:42 UTC, 426 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |
|---|---:|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 5731 | 0 | 77 (73 + 4) | 0 | 5938 | 702 | 408 MB of WAL |
| MySQL | 5709 | not counted | 47 (40 + 7) | 0 | 0 | 149 | 79151 fsyncs |
| SQL Server | 3522 | not counted | 58 (52 + 6) | 0 | 0 | 219 | 31005 log flushes |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 5837 | 599.2 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 16 | 97.0 |
| autovacuum worker | 53 | 3.9 |
| never in pg_stat_activity | 48 | 2.3 |
A process's kind is its backend_type in pg_stat_activity, read 68509 times, every 6.2 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 4421 processor-s, the workload's and the servers' included.
Server processes were read 41594 times, every 10.2 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.
