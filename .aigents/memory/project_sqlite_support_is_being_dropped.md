---
name: project_sqlite_support_is_being_dropped
description: "Magnus decided 2026-12-05 to drop Compze's SQLite support, both SqliteMemory and Sqlite; removed from Compze at main 8fc8ce9bf (2026-12-06), local default now MySql; no work on SQLite-only problems"
metadata:
  node_type: memory
  type: project
  originSessionId: 48a648eb-5113-4cf1-8120-e79dce054e26
  modified: 2026-12-05T23:10:40.471Z
---

Magnus, 2026-12-05, topic 951281e7ff5a40c38209d6e6dc842746: "I think we can pretty much say that we are doing. it.
Even if test runs get a bit slower I don't think that can motivate two sql layers that are not fully supported but must
be maintained and tested in CI." SQLite was added long ago to keep local test runs fast; it has no sane parallelism, so
it can never be a fully supported layer, and no consumer (JAStudio, Deskmancer, Cloyt) uses it.

**Why:** the effort it absorbs, and CI time and load (8 of 14 test jobs), outweigh a somewhat faster local run.

**How to apply:**
- Don't spend work on SQLite-only problems (flakes, leaks, special cases): they go away with it.
- The removal starts once the splits are in, without waiting for tuning: Magnus, "If this slows this change down at
  all, just pick the one that performs best now as the one to use locally by default." The local default becomes the
  fastest server layer by the SQL layer measurement (topic ceb798d78f4041698d07d4af8d5e133b); Windows CI moves to a
  server layer; the 9 Compze SQLite packages and DbPool.Sqlite go with their special cases; a final release says
  they're discontinued.
- Fixing SQL Server's password-login cost (Windows logins, or keeping connections across borrows) and DbPool performance
  are tuning of their own, alongside or after. Magnus expects SQL Server to be the best local performer once its logins
  are fixed.
- Deprecating them on nuget.org after the final release: Magnus said yes (2026-12-05). Moot since 2026-12-12: we no
  longer publish to nuget.org, and leave the versions there as they are.
