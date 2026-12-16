---
name: sql-server-keeps-plans-compiled-on-empty-tables
description: "SQL Server compiles a statement's plan when DbPool's fresh test tables are nearly empty and keeps it as they grow; a scan per row can result, so force the seek or index where cost must not grow"
metadata:
  node_type: memory
  type: project
  originSessionId: bdb9b98d-fe66-41b9-a48b-6599c0e7e52c
  modified: 2026-12-16T02:39:08.446Z
---

A test's database starts with empty tables, and SQL Server compiles each statement the first time it runs there and keeps
that plan. On 2026-12-16 the outbox numbering's `UPDATE … FROM OPENJSON(…)` had been compiled as a clustered scan of the
dispatching table for each row of the JSON: on threadripper a round of 500 took 1.4 s, 2-3 ms a row, which made SQL Server
look 24-41% slower than main with ten units of work at once. Whether a run got that plan depended on which database DbPool
lent it, so the same fact measured 384 and 489 tevents a second in two runs. The round's reads likewise scanned whole tables
instead of the filtered index. Fixed with `FORCESEEK`, an index hint plus `LOOP JOIN`, and the filter column included in
the filtered index (commit 36117147a, released in Compze.Tessaging.MicrosoftSql 0.11.0-alpha).

**Why:** a plan that is cheapest on an empty table can cost a scan per row later, and only some runs get it.

**How to apply:** when a SQL Server statement is slow, or slow only in some runs, look at its cached plan
(`sys.dm_exec_query_stats` with `sys.dm_exec_text_query_plan`) before theorizing. Give statements whose cost must not grow
with the table a hint that forces the seek or the index. Related: [[performance-facts-in-one-process-skew-each-other]].
