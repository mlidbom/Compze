# Two full suites sharing the MySQL DbPool service

**Keep MySQL database preparations unlimited.** On 2026-12-04 Magnus stopped the concurrency comparison because
[pooling databases with their schemas](../../Compze.DbPool/dev_docs/TODO/lending-databases-with-their-schemas.md)
changes the work being measured. These results quantify the cost of dropping databases and rebuilding tables
under the current design. The service's concurrency and the test runner's defaults stay as they were.

## Why measure it

Two simultaneous full suites on threadripper, one on six combinations and the other on four, failed 14
specifications. All 14 were on MySQL. At one sample the server was running 30 pool database drops, the oldest
for 30 seconds, alongside 19 table creations. It had 95 of 400 connections in use and had refused none for
exceeding the limit. In the 73 distinct seconds sampled around the failures, median CPU use was 28% and every
available run-queue sample was zero.

Earlier [measurements of MySQL resets](why-resets-take-seconds-on-mysql.md) found about 440 disk syncs for
creating a typical test schema and dropping it. This comparison asked whether limiting the service's
background work gave borrowers enough time to create their schemas.

## The four settings

Each row is two full suites running side by side, with 5,825 cases per suite. A preparation creates a pool
database or resets one a borrower returned. Both use the same drop-and-create SQL on MySQL. The existing
separate limit of two drops for retired databases applied in every run.

| Concurrent preparations | Failed cases across both suites | New reservations per minute | First successful wait | Median successful wait | 95th-percentile successful wait | Slower suite |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Unlimited | 481 | 85.09 | 101 ms | 0.16 ms | 4.02 s | 23 min 19 s |
| 8 | 58 | 76.39 | 635 ms | 16.77 s | 28.33 s | 25 min 37 s |
| 4 | 60 | 79.62 | 259 ms | 19.69 s | 29.09 s | 24 min 26 s |
| 2 | 75 | 78.16 | 111 ms | 22.45 s | 29.59 s | 24 min 45 s |

**Bounding preparations moved failures from schema creation to borrowing.** With unlimited preparations, 456
failed cases reported a broken SQL connection. With four preparations there were none, but 50 cases reported
that no database was ready by the 30-second deadline. Those refusals were all reported between 1 min 39 s and
5 min 17 s into the run. The server had already created 100 trial databases in the first minute. At eight
preparations, 37 cases reported readiness refusals and 14 reported expired reservations. One readiness refusal
also reported a broken connection. At two, 63 cases reported readiness refusals.

**The schema-lending design addresses substantial work on both sides of each loan.** The final MySQL sample for
unlimited preparations recorded 24,042 table creations, with 502 SQL errors and an average duration of 2.02 s per
statement. At four, it recorded 26,148 table creations, no SQL errors and an average of 0.35 s. Peak sampled
physical database count in the private pool's namespace fell from 771 to 125. The service's 100-database limit
counts databases still in service. Retired databases continue to exist until their drops complete.

None of the four settings kept both suites green. These timings describe borrowing an empty database, creating
its schema in the borrower, and dropping it after use. Once the service lends databases with their schemas
already in place, measure that workload before choosing a reset limit.

## Reproducing the comparison

Each run used a fresh loopback-only MySQL 9.7 instance on threadripper with its installed test server's settings,
and a private DbPool service with an initially empty pool. Two checkouts at `0e00f1c5c` ran `C-Test -All` with
`MySql:Microsoft:SystemTextJson:Tcp`, eight simultaneous test assemblies and eight concurrent test classes per
assembly. All four settings used the same measured service binary. The experimental cap counted the databases
in `PoolDatabaseState.Preparing` in the current ownership. [Comparison runner and service revision](https://github.com/mlidbom/Compze/blob/a159591bf/src/Compze.DbPool.MySql/dev_docs/measuring-a-mysql-test-server/measure-two-suites-with-a-private-dbpool.ps1)

The table counts failed cases from both TRX result sets. Two failures at unlimited and two at four came from the
killed-borrower specification using the same machine-wide state in both suites. Commit `f3d427b41` fixes that
fixture. All four comparisons used the same earlier client build.

The service counted new database assignments. Successful wait time starts when the reservation request reaches
the service and ends when the service assigns the database. Refused requests appear in the failures. The
database counts and statement figures came from read-only samples of the private MySQL server. The first two
comparisons averaged 10% and 9% CPU use respectively. These are single paired runs at each setting, on one
machine.
