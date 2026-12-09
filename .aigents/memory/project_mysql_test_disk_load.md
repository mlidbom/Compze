---
name: mysql-test-disk-load-investigation
description: "MySQL 'disk thrash' was a Task Manager misread — no real problem. MySql IS run locally regularly. It's wall-clock-bound on serialized InnoDB fsync barriers, not disk-bound."
metadata: 
  node_type: memory
  type: project
  originSessionId: 536d9e18-c6cc-4701-805e-66c4ab50c6aa
  modified: 2026-07-18T08:54:42.585Z
---

Investigated 2026-06-23. **CONCLUSION: there was no real problem — it was a Task Manager misread.** MySql test runs are NOT meaningfully slower than the other SQL layers and do NOT actually load the disk heavily; the alarming numbers came from a misleading Task Manager metric (details below). The durability experiment was **fully reverted — no code change kept.** Original symptom that triggered the whole investigation: MySql showed ~90% "Disk Time" + "Average response time" 600 ms+ in Task Manager for ~37 s while MsSql showed near zero. **Meta-lesson: measure whether the symptom is real (and the actual bottleneck) BEFORE designing a fix — device latency (0.33 ms, healthy) should have been the first measurement, not the last.**

**The disk is healthy and NOT the bottleneck — measured directly on Magnus's Samsung 990 PRO (2026-06-23), confirmed twice (scripted sampling + Magnus's own live Get-Counter).** Device service time `\PhysicalDisk(0 c:)\Avg. Disk sec/Transfer` = **~0.33–0.5 ms per I/O, max ~1.3 ms, zero samples near 60 ms** across full C-Test. Throughput ~42 MB/s (~0.6% of drive), ~2,400 IOPS (~0.2%), `% Disk Time` ~84–98% (queue-occupancy, NOT saturation). mysqld is the sole I/O source (Defender/MsMpEng = 0, ruled out; the two USB HDDs E:/K: dead idle). Write amplification real (~950 MB physical for KB logical) but harmless (~0.00008% TBW/run). **The 95%-active disk IS the SSD, and it still answers in 0.33 ms — it spends the 37 s waiting for MySQL to hand it the next tiny fsync-gated request. MySQL is wall-clock-bound on serialized fsync round-trips, not disk-bound.**

**Trap that cost hours: Task Manager Performance→Disk "Average response time" showed 600 ms+ while the device counter said 0.33 ms (~1800× off).** That field is NOT device service time (formula undocumented; balloons under serialized synchronous I/O) — a known "is my SSD dying?" artifact. Trust `Avg. Disk sec/Transfer`, ignore Task Manager's response-time field.

**Root cause — architectural, not a bug, and a LATENCY chain not a bandwidth load.** InnoDB gates ~2,400 page-writes/sec behind `fsync` barriers, serialized into a ~30s dependency chain: file-per-table (every `CREATE`/`DROP TABLE` = `.ibd` create/unlink + fsync), transactional data dictionary (every DDL a durable redo commit), doublewrite (every page written twice). The other engines issue far fewer sync barriers (SQL Server lazy-writes under SIMPLE recovery; SQLite = one file + WAL), so their chains are short. **Measured: reuse-DB-and-drop-tables vs drop+create-database made no fsync difference** — vindicating the existing `//I experimented with dropping objects...` comment in `MySqlDbPoolSqlLayer.ResetDatabase`.

**What helped but was rejected.** Relaxing crash-durability (`innodb_flush_log_at_trx_commit=2`, `sync_binlog=0`) cut fsyncs ~41% and the integration suite 31s→18s (spike 37s→21s, confirmed by Magnus). BUT the only in-code way to apply it is `SET GLOBAL`, which **persistently mutates the developer's entire MySQL server, weakening durability for all their other databases until reset/restart**.

**Constraint (standing): never have test/library code mutate the user's shared MySQL server (`SET GLOBAL` etc.).** `flush_log_at_trx_commit`/`sync_binlog` are GLOBAL-only (no session scope) → no safe in-code path. `innodb_doublewrite=OFF` can't be set at runtime at all (startup-only, even on 9.x — server rejects it).

**Only safe + actually-sufficient fix** (also closes the MsSql gap, since the gap is write *volume*, not fsync count): a dedicated **disposable** test MySQL with **datadir on tmpfs (RAM)** + doublewrite-off/skip-log-bin/flush=2 baked into *startup* config — opt-in, never the dev's primary server; same flags safe on CI's throwaway `mysql:8` service container. Available if revisited; not implemented. Code change was fully reverted (no trace in repo).
