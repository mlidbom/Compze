# Exactly-once throughput

How many exactly-once tessages a second one endpoint gets through to another is decided mostly by what a commit costs
its database server. That depends on the server's settings and on the drive under it, more than on the engine.

## What one tessage takes

An exactly-once tessage takes four commits, from the sender's transaction to the receiver's handling:

1. the sender's, which writes it to the outbox with the sender's own changes;
2. the receiver's, which admits it to its inbox;
3. the sender's, which records that it arrived;
4. the receiver's, in which its handler runs.

What one endpoint sends another goes one tessage at a time, in order: the next goes once the receiver has admitted the
last, and the sender has recorded it. So a pair of endpoints gets through at most one tessage for two commits, one
after the other. Several pairs go at once, and a server commits their transactions together, sharing its waits for the
drive.

## What a commit costs

- **A commit that survives a crash of the machine waits for the drive** to have it on stable media. Exactly-once
  delivery needs that: a receiver that admitted a tessage, and then lost the admission in a crash, has lost the
  tessage, since its sender has recorded it as delivered. MySQL's `innodb_flush_log_at_trx_commit = 2`, `sync_binlog = 0`
  with the binary log on, PostgreSQL's `synchronous_commit = off` and SQL Server's delayed durability each let a crash
  lose commits the server confirmed.
- **What that wait costs depends on the storage.** A drive with power-loss protection, as server drives have, answers
  it from its protected cache, in microseconds. Cloud storage confirms a write once it has replicated it: about half a
  millisecond to a few. A consumer drive without power-loss protection flushes its cache: about 1.5 ms on the desktop
  we measured.
- **MySQL waits for the drive twice at each commit while its binary log is on,** as it is by default: for its redo log,
  and for its binary log. Without replication or recovery to a point in time, `disable_log_bin` leaves one wait, with
  no durability given up.
- **On Windows, PostgreSQL and SQL Server write their logs through to the drive, and don't flush its cache.** A drive
  without power-loss protection answers such writes from its cache: their commits are fast there, and a loss of power
  can lose them. PostgreSQL's `wal_sync_method = fdatasync` has it flush. On Linux, PostgreSQL flushes by default.

## What we measured

One sender and one receiver, one unit of work after another, both endpoints' databases on one server, Debug build.
Tessages a second:

| | MySQL | PostgreSQL | SQL Server |
|---|---:|---:|---:|
| Windows desktop, consumer NVMe drive, each commit waiting for the drive | 69 | 184 | |
| The same, MySQL without its binary log | 129 | | |
| The same desktop, the servers' defaults: only MySQL's commits wait for the drive | 84 | 557 | 559 |
| GitHub's Linux runners, four processors, the servers' defaults | 114 to 220 | 383 to 388 | 147 to 228 |

Four pairs at once got three to four times what one pair got.
