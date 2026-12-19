---
name: feedback-for-now-means-pause-not-remove
description: "When Magnus says to stop something \"for now\", pause it: keep the code, switch it off so it neither runs nor fails; never remove it. 2026-12-12 I removed nuget.org support when he meant a pause; 2026-12-19 a step left failing was no pause"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-12T19:50:10.927Z
---

When Magnus says to stop using something "for now", or to get unblocked by something temporary, the change is a pause:
the capability stays, and nothing waits on it meanwhile. Removing it, its tooling or its docs is a different decision,
and needs that question put to him in those words.

**Why:** on 2026-12-12 he wrote, of nuget.org locking his account, "maybe just say forget it to public packages for now
... We need to be able to iterate". I asked "Stop publishing Compze to nuget.org ...?", without "for now", took his
"The rest sounds OK" (said of the pruning rule) as a go for all of it, and had a haigent remove nuget.org from four
repositories' release tooling, delete two of his own tools, and drop the list of pushes to rerun. His answer: "I just
wanted us to stop using it for now so that we were not blocked ... I absolutely did not mean that we should stop
publishing packages on nuget.org forever". It was all reverted the same evening.

**How to apply:**
- Carry his qualifiers, such as "for now", "temporarily" or "until", into the question I put to him and into the brief.
- A pause keeps the code and switches the step off, so that it neither runs nor fails: never leave it to fail. Magnus,
  2026-12-19, when the nuget.org job had failed every Create Releases since 12-12: "Pause does not mean it is OK for it
  to register as failed and sending me an email about a github error every single time." Its `if:` now starts with
  `false && ` (d6b6a4dc3).
- A go covers what he was answering. When his reply addresses one part, "the rest sounds OK", check that the rest was
  what I asked, before acting on a larger reading.

Related: [[feedback_teventive_design_rules_need_magnus_sign_off]] (an urgent go is no sign-off).
