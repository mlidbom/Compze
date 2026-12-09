---
name: backwards-comment-sweep-pending
description: "Pending sweep — find comments that present production defects as working-as-intended and replace them with //todo:urgent: naming the bug"
metadata: 
  node_type: memory
  type: project
  originSessionId: ab8a054c-00fe-4ada-955a-73044c8aecce
  modified: 2026-07-24T16:36:23.146Z
---

Magnus never approved the "On SQLite one corner degrades..." comment in Outbox..cs that presented the
30-second first-contact deadlock as an accepted design corner (fixed 2026-07-24 → //todo:urgent:). He wants a
codebase-wide sweep for any similar comments that normalize a live defect as working-as-intended, each replaced
with a `//todo:urgent:` comment naming the bug to fix. Such comments teach every reader (humans and agents) to
build around the defect instead of questioning it — they are how "align with documented behavior" masquerades as
honest work.

**Why:** a comment claiming a defect is settled design forecloses the questioning that would fix it; the doc
standards already ban "claims that something is settled forever".

**How to apply:** when the sweep runs, grep for hedges like "degrades", "corner", "acceptable", "by design"
near known-costly behavior; judge each against "would Magnus call this a bug?"; never delete the information —
convert it to a todo:urgent that names the bug and the fix directions. Related: [[tessaging-reliability-effort]].
