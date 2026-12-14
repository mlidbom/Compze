---
name: durable-commits-differ-by-engine-on-windows
description: "On Windows with a consumer NVMe drive, PostgreSQL's and SQL Server's \"durable\" commits don't wait for the drive (write-through answered from its cache, 0.02 ms) while MySQL's flush it twice (3.6 ms); compare engines' durable numbers only with PostgreSQL on wal_sync_method fdatasync."
metadata:
  node_type: memory
  type: project
  originSessionId: 84617cc7-585a-4617-9a95-478c8ab4b2c5
  modified: 2026-12-14T06:46:37.296Z
---

Measured 2026-12-14 on Magnus's workstation (Samsung 990 PRO, no power-loss protection), research record
`src/Compze.Tessaging/dev_docs/exactly-once-throughput-by-engine.md` (branch mysql-commit-cost until merged):

- `pg_test_fsync`: open_datasync (write-through, PostgreSQL's Windows default, and how SQL Server writes its log) 21 µs;
  fdatasync/fsync (a real flush) ~1.5 ms.
- One-row commit: PostgreSQL `synchronous_commit` on 0.15 ms, SQL Server delayed durability disabled 0.18 ms, MySQL
  1/1 with binlog 3.6 ms (redo flush + binlog flush), MySQL without binlog 1.4 ms, PostgreSQL fdatasync 1.3 ms.
- Exactly-once throughput, one pair, everything flushing: PostgreSQL 184, MySQL 69, MySQL without binlog 129.
- `sync_binlog = 0` with the binlog on is not durable either: recovery rolls back prepared transactions the binlog lost.

**Why:** "durable" settings on Windows don't make PostgreSQL and SQL Server wait for this drive, so their numbers
flatter them next to MySQL's; topic 77cb7b03ee424f4ba5401f8b43c55111 read MySQL as an order of magnitude slower.

**How to apply:** for any durable-commit comparison here, run PostgreSQL with `wal_sync_method = fdatasync` (on a
server of your own; it's server-wide) and say SQL Server has no such setting on Windows. On Linux (CI) PostgreSQL
flushes by default. Related: [[mysql-test-disk-load-investigation]].
