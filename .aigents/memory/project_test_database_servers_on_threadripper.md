---
name: project_test_database_servers_on_threadripper
description: "Since 2026-12-16 Compze tests reserve from the DbPool service on their own machine. To use threadripper set CompzeDbPoolService before building."
metadata:
  node_type: memory
  type: project
  originSessionId: a318232e-7f2d-4867-a14f-7be292cc9544
  modified: 2026-12-16T02:51:22.069Z
---

Since 2026-12-16 Compze's test builds leave the service address unset by default. The DbPool client then reserves from
the service on the machine running the test, at `127.0.0.1:7531`. On the workstation the logon task runs the service
over the local SQL Server, PostgreSQL and MySQL instances configured in `%LOCALAPPDATA%\Compze.DbPool.Service\configuration.json`.
Run `compze-dbpool-service status` to see which instances it owns and what it has lent.

To use threadripper's service, set `$env:CompzeDbPoolService='192.168.0.11:7531'` **before `C-Build`**. The build writes
the explicit address into the test programs' `*.runtimeconfig.json`. To return to local databases, remove the variable
and rebuild. `C-Test -NoBuild` uses the address in the existing build.

The workstation's three `COMPZE_*_DATABASE_POOL_MASTER_CONNECTIONSTRING` user variables point at threadripper, as they
did on 2026-12-16 (named `COMPOSABLE_…` until 2026-12-18). They are separate from DbPool client selection. Compze's PostgreSQL loading benchmark and SQL Server DDL
exploration read their respective variables directly. CI's service startup reads all three from its own environment.

**History.** Magnus moved this machine's test database load to threadripper on 2026-11-17. The three server combinations
then took 96.6 s locally and 172.2 s remotely for 4,940 tests, moving about 395 processor-seconds off the workstation.
Since 2026-12-03 one DbPool Windows service on threadripper has coordinated its reservations across machines. Whole
suites moved to CI on 2026-12-09. On 2026-12-16 Magnus chose local databases for the remaining workstation runs and
NCrunch. [Decision on the test database default](cloyt:topic?id=f688ff1f71aa4711b9faa80a5c5aaf9c)
