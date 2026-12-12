# Handoff for the SQL memory image ownership generation

The implementation and specifications are pushed on `memory-image-fences-a-lost-tables-lock`. The whole suite passed
on threadripper at `d4f664d9a` with all six combinations, 10,796 passed and 167 skipped. Two later commits document
the upgrade and address build warnings. The tip carrying code is `3ad2ba03d`. Its build has zero warnings, and the
after-measurements are below. No freeze has been requested and no release has been prepared.

The brief and the place for the numbers are on topic `26a4da2b5bc3470382af9171dfe6e864`. The starting review is
[SQL storage after lock loss or an uncertain commit](sql-storage-after-lock-loss-or-an-uncertain-commit.md).

## What protects the rows

The session that acquired the tables' process lock advances the generation before the first load. This is the reason
for the synchronous callback in `IDatabaseProcessLocks.TryTake`. A separate connection could resume a delayed
acquisition after a successor already took ownership. `TaggregateTableStorage` keeps the generation for its lifetime
and supplies it to both ordinary writes and `WriteAllToStorage`. The keepalive still reports a dead session. Before
a successor takes over, an earlier writer can still commit until the keepalive detects the loss.

| Database | Taking ownership | Admitting a write |
|---|---|---|
| SQL Server | Take an exclusive transaction-owned application lock, insert or increment the singleton generation, and commit. | The first row command takes the shared application lock and reads the generation with `READCOMMITTEDLOCK`. A stale generation throws before any row changes. |
| MySQL | Insert or increment the singleton InnoDB ownership row. Its exclusive row lock waits for admitted transactions. | The first upsert selects from the matching ownership row `FOR SHARE`. A delete uses the same locking read. If the first mutation affected zero rows, a second locking read distinguishes an admitted no-op from stale ownership. No stored routine is required. |
| PostgreSQL | Advance a `CACHE 1` sequence while holding an exclusive transaction-scoped advisory lock. The current sequence value is visible even to an older transaction snapshot. | `WriteMemoryImageRow` takes the shared transaction-scoped advisory lock and checks the sequence on its first call in the transaction. It then writes the row. Later calls write one row each under that same lock. Keeping one snapshot per command preserves the previous maximum snapshot size for large rewrites. |

These locks last until the writing transaction commits or rolls back. Handover therefore orders the successor's load
after admitted writes, even when the lifetime connection that originally held the tables has died. An upgrade from a
pre-fence writer requires an orderly shutdown of that writer. The package README records this.

## What was observed

- On the unfixed build `ab92c22a3`, all three databases failed
  `after_handover_only_the_successor_can_commit` with “Expected a System.Transactions.TransactionAbortedException, but no
  exception was thrown”. The former holder added a separate taggregate after the successor committed.
- The final fixture captures the actual open connection while its own synchronous setup records the holder. It ends
  that specific session on its reserved database using the existing database administration fixture. Earlier versions
  ended an idle PostgreSQL data connection as well or mistook multiple pooled sessions with the same application
  name for a single session. Those were fixture failures. The tests drive the stores and observe state through public APIs.
- On the fixed build, `after_handover_only_the_successor_can_commit` also rejects a delete-only unit of work and
  `WriteAllToStorage`. A fresh store loads the successor's change and sees no taggregate added by the former holder.
  `handover_waits_for_an_admitted_write_and_loads_its_commit` holds a prepared write open, ends the lifetime
  session, starts the successor's load, then lets the write commit. The successor reads the committed value.
  This exercises the server-side transaction boundary. Losing a COMMIT acknowledgement is the separate in-doubt task.
- Both specifications passed all six combinations at `d4f664d9a` (12 cases), followed by the whole-suite pass.
  `C-Build` at that SHA reported three warnings. `3ad2ba03d` makes the MySQL SQL fragment constant and gives
  fixture teardown a driver-specific switch for the reported disconnection. Verify zero warnings and run the two
  specifications on that revision. An earlier build at `320090ff2` had zero warnings, before the final MySQL change.
- Logs are under `$env:TEMP/ClaudeTooling/` with prefix
  `run-on-threadripper-Compze-memory-image-fences-a-lost-tables-lock-20261207-`. Suffix `190128.log` has the
  baseline timings, `190518.log` the three unfixed failures, and `192658.log` the 12 cases and whole-suite pass.

## Measurements and release

| Single-row commits per second, median of 3 runs | SQL Server | MySQL | PostgreSQL |
|---|---:|---:|---:|
| Before, at `24b5fa893` | 871 (806, 871, 911) | 246 (226, 246, 246) | 1,177 (1,177, 1,185, 1,148) |
| After, at `e75a3d1dd` | 723 (701, 723, 741) | 240 (191, 240, 243) | 1,006 (1,006, 1,022, 991) |
| Change | −17%, +0.24 ms per commit | within noise | −15%, +0.15 ms per commit |

Each side ran three Debug rounds per engine on threadripper with `-Alone`, Microsoft DI and NamedPipes, about three
minutes apart, the databases on the same machine. Each run warmed up with 100 commits, then timed 1,000 sequential
units of work changing one taggregate. An earlier single run of the baseline gave 763, 226 and 1,110. The cost was
posted on the topic, and the freeze waits for Magnus's answer to it. Logs: suffixes `193300.log` (after, and the two
specifications passing on all six combinations at `e75a3d1dd`) and `193554.log` (before).
For comparable timings, reserve threadripper for the measurement and run the following in the prepared Compze
checkout over SSH, as described in the `running-on-threadripper` skill.

```powershell
Import-Module ./DevScripts/Compze.psm1 -DisableNameChecking
C-Build
$env:TAGGREGATE_STORE_MEASUREMENT_FILE = Join-Path $env:TEMP 'commits-after.txt'
foreach ($layer in 'MsSql','MySql','PgSql') {
   C-Test -NoBuild -Filter 'FullyQualifiedName~when_measuring_single_row_commits' -Combinations "${layer}:Microsoft:NamedPipes"
}
Get-Content $env:TAGGREGATE_STORE_MEASUREMENT_FILE
```

Post the measured numbers and their limits on the topic before asking `compze-owner-rep` for the freeze. Send it the
short diff summary and test results. Coordinate its merge order with `memory-image-stops-on-a-commit-in-doubt`,
whose changes to the SQL layers' loads protect recovery inside the same memory image. The fence deals with handover.
Bring in current main and verify any integration changes. The six combinations are
`MsSql:Microsoft:NamedPipes`, `MsSql:Autofac:Tcp`, `PgSql:Microsoft:NamedPipes`, `PgSql:Autofac:Tcp`,
`MySql:Autofac:NamedPipes` and `MySql:Microsoft:Tcp`.

Under the owner's freeze, follow the releasing-compze-packages skill, prepare consumer-facing changelog entries, run
`C-Prepare-Release` and `C-SimulateRelease`, and send the release SHA to the owner for full CI. Fast-forward main
on the owner's go. The owner dispatches publication and removes this worktree.
