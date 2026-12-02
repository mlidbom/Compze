# Server connections during a full Compze test run

One full Compze run on threadripper, 2026-12-02, stayed well below 400 connections even before the fix.
The sampled peaks fell from 27 to 26 on PostgreSQL, 74 to 61 on MySQL and 30 to 27 on SQL Server.
The Cloyd specifications show where the leak mattered more. Two overlapping runs had exhausted PostgreSQL's 400
connections. Clearing the borrowed connection string cut a single Cloyd run's peak from 241 to 60.
Sizing a shared server also depends on which workloads overlap.

| Server | Peak clients before (idle + active) | Peak clients after (idle + active) | Highest idle, before → after | Highest active, before → after | Peak clients on DbPool databases, before → after |
|---|---:|---:|---:|---:|---:|
| PostgreSQL | 27 (20 + 7) | 26 (25 + 1) | 23 → 25 | 7 → 10 | 27 → 26 |
| MySQL | 74 (58 + 16) | 61 (38 + 23) | 58 → 41 | 23 → 23 | 52 → 42 |
| SQL Server | 30 (23 + 7) | 27 (18 + 9) | 26 → 21 | 10 → 9 | 29 → 26 |

Parentheses give the counts at the first sample with the most clients. Idle and active maxima can occur at
different times. With one run on each revision, differences in when tests ran contribute to these peaks.
The regression specification checks the effect on an individual returned database directly.

## What ran

`C-Measure-DatabaseServerConnections` sampled the three servers before, during and after `C-Test -All` with
`PgSql:Microsoft:SystemTextJson:AspNetCore`, `MySql:Microsoft:SystemTextJson:AspNetCore` and
`MsSql:Microsoft:SystemTextJson:AspNetCore` together. Both runs took threadripper's exclusive turn and used
C-Test's default parallelism of eight assemblies and eight collections per assembly. The sampler took
581 samples per server before and 493 after, including the build. Temporary CSV copies are
`C:\Dev\AgentTMP\dbpool-before.csv` and `C:\Dev\AgentTMP\dbpool-after-complete.csv`.

Each observer queried its server about once a second, excluding itself. PostgreSQL counted client backends
(idle includes idle in transaction), MySQL counted foreground clients (idle means Sleep), and SQL Server counted
user sessions (sleeping and dormant are idle). Server totals include connections to administration databases.
The DbPool subset counts databases starting with `Compze_DbPool_`, ignoring case. Shorter peaks may fall between samples.

The before-run at `59f5e8d9d` passed 7,551 tests and skipped 107. The after-run at `8840d418e` passed 7,553
and skipped 108. Each failed the same PostgreSQL endpoint specification. DROP DATABASE and its cleanup timed
out. During those commands PostgreSQL spent 59 seconds syncing files in a 64-second checkpoint before the
fix, and 130 seconds syncing in a 137-second checkpoint after it.
Both suites ran to completion and reached their sampled peaks before the failing commands.

The Cloyd measurements are in the tooling repository's
`dev_docs/measurements/postgresql-connections-in-a-full-cloyd-run-2026-12-02.md`.
