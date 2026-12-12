# Handoff for the SQL memory image after a commit in doubt

The implementation on `memory-image-stops-on-a-commit-in-doubt` is ready for release review. The verified code
commit is `6ea90784eb9832991366b561af100f0e108aa7f7`. The branch starts at the SQL storage review,
`13805bb1b`. Magnus gave the go on topic `853beb14263d4e118c351028b6d8a245`. The checkout is
`C:\Dev\Compze.worktrees\memory-image-stops-on-a-commit-in-doubt`.

## What changed

- `TaggregateUnitOfWork.OnInDoubt` notifies each session that prepared. A prepared SQL write marks its memory
  image stopped before transaction completion releases the taggregate locks. A writer that was waiting for a
  taggregate checks the stop after acquiring its lock. An open session also checks before preparing its write.
- I chose to refuse use until the store can reload itself. The first use that finds the units-of-work gate free
  reloads the committed rows and rebuilds the indexes. A failed reload leaves the store stopped for another
  attempt. Doing this inside the transaction notification would wait for the reporting unit of work itself.
  The JSON-files storage ends the process after a failed journalled commit. SQL can recover the affected memory
  image in the running host because the database keeps the committed state.
- A COMMIT can still be running on the server after the client loses its acknowledgement. Each SQL load,
  including the first load of a replacement memory image, therefore reads in its own read-committed transaction.
  SQL Server takes a shared table lock, MySQL uses `FOR SHARE`, and PostgreSQL takes a shared table lock before
  the SELECT takes its snapshot. Healthy commits issue the same SQL as before. The internal design document and
  public API remarks describe recovery.
- The separate tables-lock ownership work belongs to topic `26a4da2b5bc3470382af9171dfe6e864`. Both branches
  touch SQL storage. When merging main, preserve both changes to the load path.

## What was proven

All new specifications use the public store API, real databases and ordinary driver or server diagnostics.
MySqlConnector ends its Commit tracing activity after MySQL commits. A scoped tracing listener throws there.
The unit of work receives a real `TransactionInDoubtException`, and an independent connection reads the changed
row before recovery. The specifications cover an index lookup followed by a change to another property, a
rewrite as the first use, refusal of a writer already waiting for the taggregate, and retry after a failed reload.
On all three databases a separate specification holds a deletion uncommitted and checks that a fresh memory
image sees the deletion when the writer commits. The lost acknowledgement itself was induced on MySQL.

The focused threadripper run on `23e1b99c2` passed 14 cases across the six combinations. The 16 skips were
MySQL-specific cases on other providers. That first whole run had 10,791 passes, 183 skips and one failure.
`DummyTimeSourceTests.Now_should_return_within_100_millisecond_of_datetime_UtcNow` measured 336.7322 ms between
a frozen instant and a later wall-clock sample. On compze-owner-rep's go, separate test-only commit
`26d096de6` bounds the frozen instant by two live samples immediately before and after creating the override,
at the API's microsecond precision.

Threadripper's final whole-suite gate passed at `6ea90784e` on 2026-12-07. `C-Build` reported zero warnings
across all 84 sprojs. `C-Test -NoBuild` ran with all six combinations below. It reported 6,485 passes, zero
failures, 110 skips, and reused passes for 18 unchanged test assemblies. The corrected clock specification passed.

```powershell
C-Test -NoBuild -Combinations 'MsSql:Microsoft:NamedPipes','MsSql:Autofac:Tcp','PgSql:Microsoft:NamedPipes','PgSql:Autofac:Tcp','MySql:Autofac:NamedPipes','MySql:Microsoft:Tcp'
```

To repeat the commands on threadripper, prepare the Compze checkout with the `running-on-threadripper` skill.

[Final threadripper log](C:/Dev/AgentTMP/ClaudeTooling/run-on-threadripper-Compze-memory-image-stops-on-a-commit-in-doubt-20261207-192652.log)

## Remaining release work

1. Send compze-owner-rep the short diff summary and request the FREEZE. Report the result on topic
   `853beb14263d4e118c351028b6d8a245` as requested in the original brief.
2. Under the freeze, load the `releasing-compze-packages` skill, merge current main into this branch, and
   prepare the release with consumer-facing changelog entries. Run `C-Prepare-Release` and `C-SimulateRelease`
   following the skill, and send the verified release SHA to compze-owner-rep.
3. Compze-owner-rep runs `C-Run-FullCI`. On its go, fast-forward main from the main checkout. Compze-owner-rep
   dispatches publishing and removes the worktree after completion.

The freeze, release preparation, full CI, merge and publication are pending. The completed threadripper gate
left no open test failures.
