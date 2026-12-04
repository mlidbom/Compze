The tooling's gate (`src/assert-the-specifications-pass.ps1 -Everything`) at its main ed9c9922a, alone on threadripper, with Compze.DbPool.Service 0.3.0-alpha installed there: after dbpool-service's release of pooled service logins (main ca8395aa4). The release left out part 2, the borrower-side kept connections, so the tooling's own packages make no difference to what is measured here. The tooling had moved on since the "before" at 55d5f3a56: its build ran from scratch on the new commit, 1 180 processor-s against 375.

The gate's load: 7 613 processor-s, and 930 s on the clock from its turn: stamp checks 31, wait for the turn 0, bookkeeping 2, build 1 180, specifications but Cloyd's 3 856, failed classes again alone 36, Cloyd's runner 2 508.
Not counted: the PowerShell from the Microsoft Store that some scenarios start, with what runs in it, as Windows starts it outside every job; git and dotnet outside jobs during source stamp checks, and the shared PostgreSQL service; what Windows does for the run, as Defender scanning its files.
Measured 2026-12-04 16:51:06 to 17:06:52 UTC, 946 s; the workload exited with 0.

| Server | Physical connections started | On DbPool databases | Most clients at once (idle + active) | Most on DbPool databases at once | Server processes started | Server processor-s |
|---|---:|---:|---:|---:|---:|---:|
| PostgreSQL | 2082 | 1988 | 109 (99 + 10) | 99 | 2132 | 468 |
| MySQL | 0 | not counted | 5 (5 + 0) | 0 | 0 | 6 |
| SQL Server | 15024 | not counted | 168 (164 + 4) | 160 | 0 | 6125 |

| PostgreSQL's processes, by kind | Processes | Processor-s |
|---|---:|---:|
| client backend | 2105 | 331.2 |
| running before the workload: the postmaster, its background processes, the measurement's own connections | 14 | 134.9 |
| autovacuum worker | 24 | 1.7 |
| parallel worker | 2 | 0.2 |
| never in pg_stat_activity | 1 | 0.0 |
A process's kind is its backend_type in pg_stat_activity, read 148649 times, every 6.4 ms on average: one that never showed there lived too briefly, such as a cancel request's.

The whole machine kept its processors busy for 17878 processor-s, the workload's and the servers' included.
Server processes were read 88084 times, every 10.7 ms on average: each process's time is what it had used when last read, so a process that exited counts without its last few milliseconds.
PostgreSQL's connections are pg_stat_database's sessions, which forget a database dropped during the run; MySQL's are its Connections status, every attempt by any client; SQL Server's are its logins, by any client.

Database server connection samples: C:\Dev\AgentTMP\Compze\dbpool-service\obj\tooling-gate-after-the-dbpool-release.csv
