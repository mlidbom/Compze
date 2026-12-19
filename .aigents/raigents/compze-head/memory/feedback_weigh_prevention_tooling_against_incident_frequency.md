---
name: feedback_weigh_prevention_tooling_against_incident_frequency
description: "Magnus rejects tooling that makes a rare failure impossible when it costs far more than fixing the failures did; weigh what a check prevents against what it costs to build and keep working (2026-12-12, the binding check)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 4eb51219-afcb-4c54-9af0-a3cec66bd90c
  modified: 2026-12-12T16:42:57.816Z
---

On 2026-12-12, on topic 1f3fb3f1888040e7ba34cde0d9b13675, Magnus on the post-release binding check: breaks it prevents
happened about once a month during intense refactoring, "And to guarantee that that absolutely never can happen we are
spending orders of magnitude more time than the fixes took again and again and again at building tooling to make
mistakes impossible even in theory. and they break over and over and over again and we spend ridiculous time on getting
bug reports on them and fixing them". He had asked first: "Why do we need to write a rocketscience binary inspection tool
to verify that our released libraries work?" I had proposed replacing the check with a release design that made the
failure impossible: more machinery of the same kind.

**Why:** his time and the fproj's speed go to the product. Prevention machinery for rare, cheaply fixed failures costs
more than the failures, and keeps costing as it breaks.

**How to apply:** before proposing or keeping a check, gate or tool that prevents a failure, count how often the failure
happened and what its fix cost, and compare that with what building and keeping the tool working costs. When the
failure is rare and cheap to fix, recommend letting it happen and fixing it when it does. This goes especially for the
release tooling. Related: [[project_compze_owner_rep_owns_dbpool_after_the_move]].
