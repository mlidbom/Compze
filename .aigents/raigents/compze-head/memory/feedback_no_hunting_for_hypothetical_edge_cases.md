---
name: feedback-no-hunting-for-hypothetical-edge-cases
description: "Don't propose or brief investigations of edge-case bugs nobody has seen (Magnus 2026-12-19: 'We have tons of work'); fix what was observed, and what a decided rule demands"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-19T17:58:13.009Z
---

Don't propose, brief or let a haigent start digging for edge-case bugs that nobody has observed. Magnus, 2026-12-19, on
topic c8b2ba0f38494ae888bb2c6a6cb6591d, when I suggested checking what a DocumentDb session does if its scope ends
before the transaction it enlisted in commits: "I'd say skip this for now. We have tons of work. Let's not go digging up
potential edge case bugs to fix at the moment."

**Why:** the backlog is full of decided work; speculative bug hunts spend haigents and his attention on what may never
happen.

**How to apply:** fix defects that were observed (a failing test, a CI flake, a reproduction) and what a rule he decided
demands. When a haigent theorizes a further edge case, leave it, at most as a tagged comment at the code, and don't put a
check of it to him. Related: [[feedback-weigh-prevention-tooling-against-incident-frequency]].
