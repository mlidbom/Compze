---
name: project_test_database_servers_on_threadripper
description: "Since 2026-11-17 this machine's tests use threadripper's SQL Server, PostgreSQL and MySQL; the DbPool service a test reserves from is baked in at build time (threadripper's by default), so a local run needs CompzeDbPoolService set before the build; the measured cost; the DbPool collision hazard"
metadata:
  node_type: memory
  type: project
  originSessionId: a318232e-7f2d-4867-a14f-7be292cc9544
  modified: 2026-12-03T18:35:41.838Z
---

Since 2026-11-17 the DbPool's three `COMPOSABLE_*_DATABASE_POOL_MASTER_CONNECTIONSTRING` user environment variables on
this machine point at threadripper (192.168.0.11), set by `C-Set-TestDatabaseServers -Computer threadripper` (DevScripts,
on main from 88d1098a0). `-ThisMachine` switches back. Processes started before a switch keep the old servers.

Magnus chose this over the slower runs because this machine's overload takes priority (2026-11-17). The local services
(MSSQLSERVER, SQLTELEMETRY, SQLWriter, MySQL97, postgresql-x64-18) were stopped and set to start manually: switching back
means starting them too, which needs an elevated shell.

Threadripper was opened up for it: MySQL `root@'%'`, a pg_hba.conf line for 192.168.0.0/24 (the original file saved as
`pg_hba.conf.before-lan-access`), SQL Server TCP on 1433 with mixed mode and `sa`, and firewall rules for 1433 and 5432
from the local subnet. All with the password Development!1, as CI uses.

**Measured cost:** the three server combinations (MsSql, PgSql, MySql with Microsoft:Newtonsoft:NamedPipes, 4,940 tests)
took 96.6 s against this machine's servers, 172.2 s against threadripper's. A bare round trip is 0.33 ms there against
0.10 ms locally, and threadripper's 1950X is far slower per thread than this machine's 9950X3D. In exchange, about 395
processor-seconds of database work per run leave this machine.

**Hazard:** the DbPool tracks which pool databases are in use per machine only, and every machine names them the same
(`Compze_DbPool_0001`…). Tests run on threadripper itself (it has a Compze checkout) against its own servers would reset
this machine's databases mid-test. Decided (Magnus, 2026-11-17): the DbPool becomes a pool service over Tessaging once
the TCP transport is on main, with no per-machine names in the meantime: no tests run on threadripper before then. See
`src/Compze.DbPool/dev_docs/TODO/a-pool-service-shared-across-machines.md` (dda2fbf13).

**The hazard's end, 2026-12-03:** the DbPool service (branch `dbpool-service`, release pending) runs on threadripper as
the Windows service `Compze.DbPool.Service`, owning its three servers under the pool name `compze_dbpool` (Magnus: "I agree
one service only", topic b0b85d390b3b44efa7696f850df98e8d). Installed as a global tool from the prepared build, configured
in `C:\ProgramData\Compze.DbPool.Service\configuration.json`, log `service.log` beside it, a firewall rule for its program.
On this machine `COMPOSABLE_DBPOOL_SERVICE=192.168.0.11:7531` is set beside the connection strings, which code before the
release ignores. Once released: reinstall it there from nuget.org.

**How to apply:** when server-combination tests time out on connecting, check that threadripper is up before suspecting
code; `C-Set-TestDatabaseServers` without switches shows the current choice. After the release, a reservation that waits
30 s and throws means threadripper's service isn't running: `Get-Service Compze.DbPool.Service` there. Related:
[[project_mysql_test_disk_load]].

**Which service a test reserves from is decided at build time (found 2026-12-15).** `Directory.Build.targets` sets the
build property `CompzeDbPoolService` to threadripper's, `192.168.0.11:7531`, for every test project, and the build writes it
into each test project's `*.runtimeconfig.json`. An environment variable `CompzeDbPoolService` set only for `C-Test -NoBuild`
changes nothing: the run still loads threadripper's servers. For a run on this machine's servers, set
`$env:CompzeDbPoolService='127.0.0.1:7531'` before `C-Build` (MSBuild takes environment variables as properties), and check
with `grep DbPool.Service test/*/bin/Debug/net11.0/*.runtimeconfig.json`. A run against threadripper's servers needs
machine-manager's slot like any load there.
