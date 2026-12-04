# Two full Compze suites sharing a MySQL DbPool service

## What the shared server showed

On 2026-12-04 two full suites on threadripper, one on six combinations and the other on four, failed 14 specifications.
All 14 failures were on MySQL. Ten surfaced a broken connection while releasing the schema-creation lock, two reached
their first socket connect with an expired test deadline, and two reported expired database reservations. In the five
seconds leading up to each failure and the second of failure, the machine stall recorder had 73 distinct samples.
CPU use ranged from 9% to 51%, with a median of 28%. Every available run-queue sample was zero.

MySQL had 30 pool database drops in progress, the oldest for 30 seconds, alongside 19 table creations. It had 95 of
400 connections in use and had refused none for exceeding the limit. The earlier [reset measurements](why-resets-take-seconds-on-mysql.md)
found that creating a typical test schema and dropping it takes about 440 disk syncs on InnoDB. The question here was
whether limiting background work would leave enough capacity for borrowers to create their schemas.

## The comparison

Each run started a fresh loopback-only MySQL 9.7 instance on threadripper using its installed test server's settings,
and a private DbPool service with an initially empty pool. Two independently built checkouts of commit
`0e00f1c5c` ran `C-Test -All` together on `MySql:Microsoft:SystemTextJson:Tcp`. Each suite had 5,825 cases.
The database server and the DbPool service stopped at the end of each run.

The service binary was built at `a159591bf` on `experiment/mysql-dbpool-preparation-concurrency`. The limit applies
to creating and resetting pool databases. On MySQL both run `DROP DATABASE IF EXISTS` and `CREATE DATABASE`.
Cleanup of retired databases has its existing separate limit of two drops. The service counts a new reservation when
it assigns a database to a borrower. Its timings run from the reservation request arriving at the service to its
fulfilment. A request refused at the 30-second deadline contributes to failures and does not enter the successful
wait percentiles.

`measure-two-suites-with-a-private-dbpool.ps1` in [the measurement tools](measuring-a-mysql-test-server/) runs the
two complete suites. Each trial retains both TRX result sets, each suite's log and times, and the service's
reservation summary. Four-second MySQL samples counted active pool database drops and foreground table creations.
Peak counts are observations. They can miss activity between samples. Time summed across SQL statements includes
overlapping waits.

## Results at eight test classes per assembly

| Concurrent preparations | Failed cases, both suites | New reservations per minute | First successful wait | Median successful wait | 95th-percentile successful wait | Slower suite |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Unlimited | 481 | 85.09 | 101 ms | 0.16 ms | 4.02 s | 23 min 19 s |
| 8 | 58 | 76.39 | 635 ms | 16.77 s | 28.33 s | 25 min 37 s |
| 4 | 60 | 79.62 | 259 ms | 19.69 s | 29.09 s | 24 min 26 s |
| 2 | 75 | 78.16 | 111 ms | 22.45 s | 29.59 s | 24 min 45 s |

The unlimited run had 456 failed cases reporting a broken SQL connection. The four-preparation run had none.
Fifty cases then reported that no database was ready within 30 seconds, all between 1 min 39 s and 5 min 17 s into
the run. With eight preparations, 37 cases reported that refusal, 14 reported expired reservations and one reported
a broken connection. The latter also reported a refusal, so these message counts overlap.

Peak sampled physical databases in the private pool's namespace fell from 771 with unlimited preparations to
125 with four and 126 with eight. The service's 100-database limit counts databases still in service. Retired
databases continue to exist until their drops complete. With four preparations the final sample recorded
26,148 table creations with no SQL errors, against 24,042 with 502 errors in the unlimited run.

All results above include the cases the test runner reported. Two of the failures at unlimited and two at four
came from a separate test-fixture collision. Both suite copies used the same machine-wide state for the
killed-borrower specification. Commit `f3d427b41` isolates that state. All comparison runs kept the same client
build, including that fixture.

### What a service limit alone achieved

| Concurrent preparations | Failed cases mentioning a broken connection | Failed cases mentioning a 30 s readiness refusal | Failed cases mentioning an expired reservation | Mean CREATE TABLE duration in the last MySQL sample | CREATE TABLE errors in that sample |
| --- | ---: | ---: | ---: | ---: | ---: |
| Unlimited | 456 | 0 | 12 | 2.02 s | 502 |
| 8 | 1 | 37 | 14 | 0.62 s | 0 |
| 4 | 0 | 50 | 2 | 0.35 s | 0 |
| 2 | 0 | 63 | 2 | 0.22 s | 0 |

Restricting preparations let the borrowers create tables much faster. At four, the slowest suite still took about
a minute longer than at unlimited, and 50 cases hit the service's 30 s wait for a ready database. Each of the four
settings failed at the normal eight test classes per assembly. These measurements establish the tradeoff. They do
not establish a service limit that can keep two full MySQL suites green at that demand.

The stall recorder listed the two suite processes in each comparison. Across the first two comparisons, mean
processor use measured 10% at unlimited and 9% at four. The four-preparation run's borrowers reached the
100-database inventory in its first minute. The first readiness refusal was reported after that inventory had
already been created.

## Endpoint stop

Separate private registry directories had shared one operating-system mutex because the testing hosts chose the
same registry identifier. In eighteen baseline worker snapshots, thirteen of fifteen retraction stacks were in
`IMutex.MutexCE.TryTakeLock`. The other two were opening or sizing the backing file. The child endpoint-host
specifications also used a fixed registry identifier. One child was in the announcement's mutex wait in two
snapshots nine seconds apart. Using the fixture's directory identifier for its registry preserves sharing between
that fixture's endpoints and processes while isolating independent hosts. The stop diagnostic now identifies the
announcer or delivery join in progress. These changes preserve the ordering of every drain and process-ownership join.
