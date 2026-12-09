---
name: feedback_no_flake_hunts_during_a_major_restructuring
description: "Hunting a single test's flake waits until a major restructuring of the code it runs through, such as DbPool's extraction, is complete: findings made mid-way go stale (Magnus 2026-12-05)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48a648eb-5113-4cf1-8120-e79dce054e26
  modified: 2026-12-05T05:14:50.384Z
---

Don't start or keep hunting a single test's flake while a major restructuring of the code it runs through is under way,
such as DbPool's extraction into its own fproj. Magnus, 2026-12-05, topic 66e36fa0ba6d425c96dd616826274958:
"sand-grain-flake-bug hunts in the middle of a major extraction sounds to me like it will do little but cause tons of
extra work that will become invalid instantly as the extraction continues".

**Why:** the restructuring rewrites the code the flake runs through (DbPool's own protocol replaced its client's
sockets), so the evidence, the cause and the fix can all go stale before they land.

**How to apply:** record the flake (a topic, the dump, the failing specification) and queue it; pause a hunt under way
once its findings are written down; resume after the restructuring, re-checking the findings against the new code first.
A fix already finished and outside the restructured code still releases. Related: [[feedback_watch_ci_after_pushing]].
