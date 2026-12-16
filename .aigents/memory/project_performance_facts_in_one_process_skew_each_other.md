---
name: performance-facts-in-one-process-skew-each-other
description: "Measurement facts run together in one test process skewed each other by up to 40%, in an xUnit order that differs between builds; to compare builds, run each fact in a process of its own"
metadata:
  node_type: memory
  type: project
  originSessionId: bdb9b98d-fe66-41b9-a48b-6599c0e7e52c
  modified: 2026-12-16T02:39:02.799Z
---

In the outbox-rounds study (2026-12-16, on threadripper), the `CounterLockStudyMeasurements` facts run in one test process
measured a receiver's tries at 1.2 ms or 1.8 ms depending on what had run before them in the process. Neither a tenth of a
round of warmup nor 1,000 tevents before the first fact removed it. xUnit's order of the facts differs between two builds'
assemblies (their checkouts' paths differ), so a class run compared the builds under different conditions: it showed
`AsAdmitted` 15-35% worse with the rounds, where each fact alone showed it 3-25% better. Run each in a process of its own
(`C-Test -Filter` on one fact), the builds alternating, and repeated runs varied by 3% at most. What carries over between
facts was not found.

Magnus, 2026-12-16 on topic ae0d52e1843546d4824ab6453b743960: benchmarks are rare, so no process change unless it recurs.

**Why:** a comparison of builds measured fact-by-fact in one process can show a loss or gain that is only the order.

**How to apply:** when measurements compare builds, run each fact in a test process of its own, alternating the builds,
several rounds each. See also [[sql-server-keeps-plans-compiled-on-empty-tables]].
