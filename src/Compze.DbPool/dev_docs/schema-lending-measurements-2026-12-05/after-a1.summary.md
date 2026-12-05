Measured 2026-12-04 23:53:36 to 00:07:10 UTC, 814 s; the workload exited with 1.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s | Durable writes |
|---|---:|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 2077 | 1685 | 39 (38 + 1) | 37 | 5007 | 667 | 943 MB of WAL |
| MySQL | 3890 | not counted | 54 (45 + 9) | 39 | 0 | 429 | 306523 fsyncs |
| SQL Server | 3592 | not counted | 52 (51 + 1) | 43 | 0 | 1071 | 59739 log flushes |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 4929 | 537.9 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 13 | 125.4 |
| never in pg_stat_activity | 48 | 2.3 |
| autovacuum worker | 30 | 1.6 |
A process's kind is its backend_type in pg_stat_activity, read 133221 times, every 6.1 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 5993 processor-s, the workload's and the servers' included.
Server processes were read 82750 times, every 9.8 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.
Durable writes are the whole server's, by every client and its own background work: PostgreSQL's WAL written, MySQL's fsyncs of InnoDB's files and the binary log, SQL Server's log flushes.
