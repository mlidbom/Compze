Measured 2026-12-05 01:14:29 to 01:19:47 UTC, 318 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |
|---|---:|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 0 | 0 | 4 (4 + 0) | 0 | 0 | 25 | 0 MB of WAL |
| MySQL | 11875 | not counted | 234 (149 + 85) | 0 | 0 | 308 | 135012 fsyncs |
| SQL Server | 1 | not counted | 19 (19 + 0) | 0 | 0 | 11 | 290 log flushes |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| running before the workload: the postmaster, its background processes, the measurement's own connections | 15 | 25.3 |
A process's kind is its backend_type in pg_stat_activity, read 51110 times, every 6.2 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 3811 processor-s, the workload's and the servers' included.
Server processes were read 29852 times, every 10.6 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.
