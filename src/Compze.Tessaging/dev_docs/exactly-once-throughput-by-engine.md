# Exactly-once throughput by database engine: why MySQL measured four times slower

The research of 2026-12-14 into why exactly-once Tessaging handled 84 tessages a second on MySQL, against 557 on
PostgreSQL and 559 on SQL Server, on Magnus's workstation with each server set to wait for the disk at a commit: topic
77cb7b03ee424f4ba5401f8b43c55111, from the numbers of `ExactlyOnceThroughputPerformanceTests`.

## The answer

- **Most of the factor is that only MySQL's commit waited for the drive.** On Windows, PostgreSQL's default
  `wal_sync_method`, open_datasync, and SQL Server write their logs through to the drive and don't flush its cache. This
  machine's drive, a consumer NVMe drive with no protection of its write cache against a loss of power, answers such a
  write from its cache in 0.02 ms. A flush of that cache, which MySQL asks for, takes 1.5 ms. So their commits here
  would not survive a loss of power.
- **MySQL asks for two flushes at each commit,** its redo log's and its binary log's, while the binary log is on, as it
  is by default. That is MySQL's own cost. With PostgreSQL made to flush too, one pair got 184 a second on PostgreSQL
  and 69 on MySQL; MySQL without its binary log, 129.
- **Compze does the same on each engine:** four commits for each tessage, two of them one after the other on the pair's
  delivery stream. At 1.5 ms a flush, that is all the time a tessage takes on this machine. No lock waits, deadlocks or
  retries on MySQL. Nothing in Compze waits for the disk on MySQL alone.
- **MySQL's processors and round trips cost more too:** with no commit waiting for the disk, one MySQL pair gets 40% of
  a PostgreSQL pair's throughput, four pairs 85%. Not explained yet.
- **On Linux,** on GitHub's runners, whose disk flushes in 0.1 ms, MySQL's throughput is SQL Server's, and
  PostgreSQL's is about twice either (section 4).

| One pair, one after another, tessages a second | MySQL | PostgreSQL | SQL Server |
|---|---:|---:|---:|
| This machine, as the test's table measured "disk" | 84 | 557 | 559 |
| This machine, every commit waiting for the drive | 69 | 184 | no setting found for it |
| The same, MySQL without its binary log | 129 | | |
| GitHub's Linux runners, the servers' defaults | 114-220 | 383-388 | 147-228 |

## What was measured

`test/Compze.Tests.Performance.Internals/Tessaging/ExactlyOnce/ExactlyOnceThroughputPerformanceTests.cs`: one Sender
publishes exactly-once tevents to one Receiver, one unit of work after another, Debug build, named pipes. Its doc comment
holds the table of 2026-12-14. "Disk" there meant:

- MySQL 9.7: `innodb_flush_log_at_trx_commit` 1, `sync_binlog` 1, binary log on, `innodb_flush_method` unbuffered.
- PostgreSQL 18: `synchronous_commit` on, `fsync` on, `wal_sync_method` open_datasync, the default on Windows.
- SQL Server 2025: delayed durability disabled.

The machine: AMD Ryzen 9 9950X3D, Windows 11, one Samsung 990 PRO NVMe drive.

## 1. What Compze does for each tessage is the same on each engine

Counted on MySQL with `performance_schema`'s statement digests, over 31 tessages of the fact that publishes one after
another (the receiver's database, then the sender's):

| Where | Statements for each tessage | Commits |
|---|---|---|
| Sender, the unit of work | the counter's upsert, its read, the tessage's insert and its dispatching row's | 1 |
| Sender, the delivery stream | the predecessor's read; after the receiver's answer, `UPDATE ... SET IsReceived = 1` on its own | 1 |
| Receiver, admission | the admission row's update, the inbox row's insert, in one transaction | 1 |
| Receiver, handling | the claim (`SELECT ... FOR UPDATE`), the handler, the status's update, in one transaction | 1 |

Each commit there took 4.7 to 5.0 ms on average. On PostgreSQL, with `wal_sync_method` fdatasync, the client backends
synced the WAL 3.85 times for each of 181 tessages (`pg_stat_io`): the same four commits, less the few that shared a
sync.

The delivery stream (`TessagingConnection.ExactlyOnceDeliveryStream.TrySend`) waits for the receiver's admission to
commit, and then for its own mark of the tessage as received to commit, before it sends the next. So a pair delivers at
most one tessage for two commits, one after the other. The unit of work's commit and the handling's run beside them.
That is the limit in-order-per-key-design-study found (topic 04775377e88f47859ef8f19263734936).

MySQL's statements differ from PostgreSQL's in small ways only: the counter's upsert and read are two statements where
PostgreSQL's `RETURNING` makes one, and MySqlConnector sends `SET NAMES` with each connection's reset. Neither waits for
the disk.

## 2. What one commit costs each engine on this machine

`pg_test_fsync -s 2`, PostgreSQL 18's, on the drive:

| Way of syncing one 8 kB write | µs |
|---|---:|
| open_datasync (write-through: `FILE_FLAG_WRITE_THROUGH`) | 21 |
| fdatasync (a flush of the drive's cache) | 1,455 |
| fsync | 1,533 |

21 µs is less than flash takes to be written: the drive answers a write-through write from its cache. SQL Server writes
its log the same way on Windows.

`dev_docs/Misc-Exploration/what-a-durable-commit-costs.cs`: one-row insert transactions, one after another on one
connection, 300 or 500 timed after 50, in a quiet minute (processors under 30% busy). The commit's median:

| Server, as set up | Commit, median | Commits a second |
|---|---:|---:|
| MySQL 9.7, `innodb_flush_log_at_trx_commit` 1, `sync_binlog` 1 | 3.6 ms | 258-290 |
| MySQL, 1 and `sync_binlog` 0: the redo log's flush alone | 1.4-1.7 ms | 429-534 |
| MySQL, 2 and `sync_binlog` 1: the binary log's flush alone | 1.4 ms | 534 |
| MySQL, 2 and 0: no flush | 0.14 ms | 2,899 |
| PostgreSQL 18, `synchronous_commit` on, open_datasync | 0.15 ms | 3,253-3,450 |
| PostgreSQL 18, `synchronous_commit` on, fdatasync | 1.3 ms | 532 |
| SQL Server 2025, delayed durability disabled | 0.18 ms | 1,511 |

So each flush costs about 1.5 ms here, as `pg_test_fsync` says, and MySQL's durable commit is two of them.
`innodb_log_writer_threads` OFF cut the redo log's fsyncs from about 1.8 a commit to 1.1, and the commit by about 0.1
ms only.

## 3. On equal terms: PostgreSQL made to flush

The throughput test against servers of my own on this machine: a console `mysqld` 9.7 and a PostgreSQL 18 cluster,
each with its own data folder on the same drive, and a DbPool service of my own over them. Only their commit settings
change from row to row. Four rounds, each run started while the processors were under 30% busy. Tessages a second,
each round's, then their median:

| Server, as set up | One after another, tevents | Four pairs at once, in all |
|---|---|---|
| MySQL, 1 and `sync_binlog` 1: two flushes | 64, 60, 73, 78: **69** | 223, 284, 188, 189: **206** |
| MySQL, 1 and `sync_binlog` 1, `innodb_log_writer_threads` OFF | 70, 70, 101, 94: **82** | 340, 342, 226, 291: **316** |
| MySQL, 1 and `sync_binlog` 0: the redo log's flush alone | 131, 120, 120, 120: **120** | 216, 424, 238, 365: **301** |
| MySQL, 2 and `sync_binlog` 1: the binary log's flush alone | 144, 141, 137, 47: **139** | 250, 389, 216, 356: **303** |
| PostgreSQL, fdatasync: one flush | 184, 184, 125, 185: **184** | 607, 611, 588, 546: **597** |
| PostgreSQL, open_datasync: no flush, as measured before | 710, 643, 626, 319: **635** | 897, 1851, 1807, 1012: **1410** |

MySQL's fact times 30 tessages, PostgreSQL's 180, as their limits give them: MySQL's rounds vary more.

- **With one flush a commit each, MySQL gets 120 to 139 where PostgreSQL gets 184:** PostgreSQL's is 1.3 to 1.5 times
  MySQL's, against 6.6 times in the test's table (557 against 84). MySQL's second flush halves it again: 184 against 69
  is 2.7 times.
- **Four pairs at once share their flushes** on both engines (group commit): three to four times one pair.
- **The flushes add up to what was measured.** Both endpoints' databases are on one server, and each tessage takes four
  commits (section 1). At 1.5 ms a flush, MySQL's two flushes a commit make 8 flushes, 12 ms, for each tessage: 83 a
  second, where 69 to 84 were measured. PostgreSQL's one flush a commit makes 4, 5.8 ms: 172 a second, where 184 was.

With no commit waiting for the disk, three rounds:

| Server, as set up | One after another, tevents | Four pairs at once, in all |
|---|---|---|
| MySQL, 2 and `sync_binlog` 0 | 305, 134, 466: **305** | 1518, 1445, 1687: **1518** |
| PostgreSQL, `synchronous_commit` off | 768, 851, 526: **768** | 1802, 2319, 1417: **1802** |

So without the disk, one MySQL pair gets about 40% of what one PostgreSQL pair gets, and four pairs about 85%. That
part of MySQL's cost is the processors' and the round trips', not the disk's (section 6).

MySQL restarted with `--disable-log-bin`, four rounds. One commit then took 1.36 to 1.44 ms, 480 to 521 a second: the
same as PostgreSQL's with fdatasync.

| MySQL without its binary log | One after another, tevents | Four pairs at once, in all |
|---|---|---|
| `innodb_flush_log_at_trx_commit` 1: one flush, durable | 158, 136, 73, 121: **129** | 541, 262, 338, 333: **336** |
| `innodb_flush_log_at_trx_commit` 2: no flush | 537, 401, 332, 381: **391** | 612, 1502, 1387, 785: **1086** |

So durable without the binary log, MySQL gets 129 a second, against 69 with it and PostgreSQL's 184.

## 4. On Linux

On GitHub's `ubuntu-latest` runners (4 processors), with the servers CI runs, in service containers as they come:
MySQL 8.4.13 (`innodb_flush_log_at_trx_commit` 1, `sync_binlog` 1, binary log on, O_DIRECT), PostgreSQL 17.12
(`synchronous_commit` on, fdatasync) and SQL Server 2022. Two runners for each engine, six runs of the five facts on
each, Debug, named pipes: GitHub runs 49226951370 (MySQL, SQL Server) and 49227694650 (PostgreSQL), from branch
`flake-hunt/exactly-once-throughput-by-engine`. A runner's disk flushes in 28 to 90 µs (`pg_test_fsync`'s fdatasync):
Azure's host cache answers it.

Medians of each runner's six runs, tessages a second:

| | One commit, median | One after another, tevents | Four pairs at once, in all |
|---|---:|---:|---:|
| MySQL 8.4 | 0.39 ms, 0.95 ms | 220, 114 | 256, 224 |
| PostgreSQL 17 | 0.14 ms, 0.28 ms | 388, 383 | 514, 477 |
| SQL Server 2022 | 0.59 ms, 0.86 ms | 228, 147 | 322, 243 |

- **MySQL's commit there:** 0.39 and 0.95 ms with both flushes, 0.25 and 0.50 ms without the binary log's
  (`sync_binlog` 0), 0.30 and 0.66 ms without the redo log's (`innodb_flush_log_at_trx_commit` 2).
- **The runners differ** by as much as the engines: the MySQL runner whose commit took 0.95 ms got half the other's
  throughput. One runner's numbers say little; the medians of two do.
- **So on Linux MySQL keeps up with SQL Server, and PostgreSQL gets 1.7 to 3 times either.** Where a flush costs a tenth
  of a millisecond, what a tessage costs the processors decides, not the disk. Section 3's no-disk rows say MySQL's
  costs about twice PostgreSQL's on this machine too.

## 5. What a MySQL server can be set to, and what it gives up

Compze's exactly-once guarantee rests on a commit surviving what follows it: a receiver that confirmed a tessage's
admission, and then lost the admission in a crash, has lost the tessage, since its sender has recorded it as received.

- **`innodb_flush_log_at_trx_commit = 1` and `sync_binlog = 1`, MySQL's defaults, are what the guarantee needs while the
  binary log is on.**
  - `innodb_flush_log_at_trx_commit = 2` leaves the redo log in the operating system's cache at a commit: a crash of
    the machine, or a loss of power, loses up to a second of confirmed commits.
  - `sync_binlog = 0` does the same through the binary log. With the binary log on it decides what commits: at recovery,
    MySQL commits a transaction InnoDB prepared only if its binary log holds it, and rolls the rest back
    (`binlog::Binlog_recovery`). So the "redo log's flush alone" rows above are not durable either.
- **`disable_log_bin` (`skip-log-bin`) is the one way to one flush a commit that stays durable.** It gives up what the
  binary log is for: replication, and recovery to a point in time. It took one pair here from 69 to 129 a second.
- **On a drive with power-loss protection,** as server drives and most cloud block storage have, a flush is answered
  from the protected cache: the second flush then costs little. Section 4's runners flush in 0.1 ms.
- **`innodb_log_writer_threads` OFF,** which MySQL's manual suggests for a server with few concurrent commits, cut the
  redo log's fsyncs from about 1.8 a commit to 1.1, and got one pair 82 a second against 69. Measured on one machine
  only.

## 6. What Compze could change

- **Nothing Compze does is MySQL's alone.** The statements and commits are those of every engine (section 1). Across
  every run on my MySQL server: no deadlock, no lock timeout, no rollback. Its 76 row lock waits were all on the
  outbox's counter row, under ten units of work at once, where the counter row serializes a pair's commits by design.
- **The lever is the delivery stream's two commits for each tessage, one after the other,** on every engine. Delivering
  a pair's waiting tessages several at a time, in one admitting transaction and one mark, shares those commits among
  them. That is the design study proposed on topic 04775377e88f47859ef8f19263734936. On MySQL here it would turn two
  waits of 3.6 ms for each tessage into two for each batch.
- **The sender's mark of a tessage as received needs no durability:** a mark a crash loses makes the sender deliver
  the tessage again, which the receiver acknowledges as a duplicate. PostgreSQL could commit it with
  `SET LOCAL synchronous_commit = off`, and SQL Server with `DELAYED_DURABILITY = ON` where the database allows it.
  MySQL has no such setting for one transaction. On the stream's path, that would halve the waits on PostgreSQL and SQL
  Server, not on MySQL. It belongs in the same study, which would have to show that it keeps the guarantee's
  construction: a mark that lags is what stranding reads (`IsStranded`, `IsReceived`).
- **Not explained: why one MySQL pair, with no commit waiting for the disk, gets 40% of what a PostgreSQL pair gets**
  (section 3). Candidates, none measured: the counter's read as a statement of its own, where PostgreSQL's `RETURNING`
  makes one; statements MySQL doesn't prepare, where Npgsql's are prepared; `CHAR(36)` keys in `utf8mb4`, where
  PostgreSQL has `uuid`; the binary log's work at each commit even unsynced (without it, 391 against 305). A profile of
  one pair would say which.

## How to repeat it

Leave the machine's installed servers as they are: run servers of your own, on ports of your own.

1. **A MySQL server of your own:** a `my.ini` with its own `port`, `datadir`, `log-error`, `mysqlx=OFF`,
   `max_connections=2000` and the commit settings to measure, then
   `mysqld --defaults-file=<my.ini> --initialize-insecure` and `mysqld --defaults-file=<my.ini>`, with
   `--disable-log-bin` to measure it without the binary log. `SET GLOBAL innodb_flush_log_at_trx_commit`, `sync_binlog`
   and `innodb_log_writer_threads` change the rest while it runs.
2. **A PostgreSQL cluster of your own:** `initdb -D <folder> -U postgres -A trust`, a `port` and `max_connections = 500`
   in its `postgresql.conf`, `pg_ctl start -D <folder>`. `ALTER SYSTEM SET wal_sync_method = 'fdatasync'` and
   `SELECT pg_reload_conf()` change how it syncs.
3. **A DbPool service over them,** from a tool folder of your own, so that the machine's tool's files stay free for its
   updates: `dotnet tool install Compze.DbPool.Service --tool-path <folder>`, a configuration with `"Port"` and the two
   master connection strings, `compze-dbpool-service run --configuration <file> --address-file <file>
   --stop-when-stdin-closes` with its standard input held open.
4. **The throughput test, built against that service:** `dotnet build
   test/Compze.Tests.Performance.Internals/Compze.Tests.Performance.Internals.csproj -maxCpuCount:4 -nodeReuse:false
   -lowPriority -p:CompzeDbPoolService=127.0.0.1:<port>`, then, each run while the processors are under 30% busy,
   `C-Test -NoBuild -Filter "FullyQualifiedName~OneAfterAnother_publishes|FullyQualifiedName~FourPairsAtOnce"
   -Combinations 'MySql:Microsoft:NamedPipes' -KeepResultsIn <folder>`. Each fact's rate is in its TRX's `StdOut`.
5. **One commit:** `dotnet run --file dev_docs/Misc-Exploration/what-a-durable-commit-costs.cs -- mysql
   "Server=127.0.0.1;Port=<port>;Uid=root;Pwd=;" 300`, and `pgsql` or `mssql` with their connection strings.
6. **The drive:** `pg_test_fsync -s 2 -f <a file on the drive>`, from PostgreSQL's `bin` folder.
7. **What Compze does for each tessage:** on MySQL, `TRUNCATE TABLE performance_schema.events_statements_summary_by_digest`,
   one fact, then the digests by schema and `SHOW GLOBAL STATUS`'s deltas; on PostgreSQL, `pg_stat_io`'s WAL `fsyncs`
   before and after, with fdatasync.
8. **On Linux:** the commits of branch `flake-hunt/exactly-once-throughput-by-engine`, whose hunt runs the throughput
   facts and the one-commit probe on each engine, in CI's service containers, and prints the rates.
