---
name: project-dbpool-heartbeat-reversion
description: DbPool lease-heartbeat + reset-retry machinery (2026-07-18) was reverted 2026-07-20; the real fix was the MySqlConnector switch.
metadata: 
  node_type: memory
  type: project
  originSessionId: 900e9517-ee3d-4c36-8713-4934bf8bdf5f
  modified: 2026-07-20T06:21:51.877Z
---

On 2026-07-20 the whole 2026-07-18 DbPool hardening batch was erased: `4d5798404` (TEMP MySql lock
diagnostics), `6af074689` (lease heartbeat thread), `531df8ab6` (`WeakReference` follow-up), `df0a8509e`
(abandon-and-retry loop + MySql `lock_wait_timeout = 3`). `src/Compze.DbPool/` core files were restored
byte-identical to `8bbebdbf7` (2026-07-11); `MySqlDbPoolSqlLayer.cs` restored to the same baseline plus only
`using MySqlConnector;`.

**Why it mattered:** the heartbeat replaced lease expiry — a bounded, always-firing self-heal — with one that
fires only on *process death*. NCrunch reuses runner processes, so a pool leaked or pinned by a hung test held
its databases indefinitely, exhausting the 50-database machine-wide pool until Magnus restarted NCrunch. The
worst amplifier was the interaction nobody looked at: `df0a8509e`'s retry loop abandons up to 4 databases per
troubled reservation while still reserved, and `6af074689`'s heartbeat renewed *every* database held by the
pool id — including the abandoned ones — so a correctly-behaving pool burned databases permanently.

**The lesson that generalizes:** a fixed lease of length L *is* "heartbeat with maximum reservation lifetime
L". The heartbeat contributed only the removal of the bound. Magnus's verdict on the batch: "speculative
hysteria" chasing a misdiagnosis — the real fix was the MySqlConnector driver switch (`063d64d4b`), plus
`a367de3a7` which removed the stranded peer-registry transaction that caused the blocked `DROP DATABASE` in
the first place.

**Known residue:** `src/Compze.Internals.SystemCE/ThreadingCE/ThreadCE.cs` (`JoinCE`) came from `531df8ab6`
but three later Compze.Tessaging call sites depend on it, so it was kept and flagged rather than deleted.

See [[feedback-revert-speculative-work-wholesale]] for how Magnus wants reverts done.
