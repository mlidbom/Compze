---
name: feedback-an-aigents-terms-are-not-process
description: "machine-manager decides only when an aigent gets to run something; its terms, such as a node count, are never process, and writing them into rules, skills, defaults or briefs needs Magnus's word"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-14T12:49:18.166Z
---

machine-manager decides when an aigent gets to run something, and nothing else. Magnus, 2026-12-14: "They dictate
NOTHING other than when an aigent gets to run something. NOTHING". The node count of a build is ours, 8 by default
across the fprojs; whether that default should change is discussed with Magnus.

What machine-manager or another aigent answers to one request applies to that request alone. Writing it into a Compze
rule, a skill, a default or a standing line in every brief makes it process, and a new rule needs Magnus's word.

**Why:** 2026-12-14, topic 778becd723464367aaf3f80275d807e1. My haigent build-commands-take-the-machines-terms wrote
machine-manager's "4 nodes need no gap, 8 ask for one" into Compze's build-and-test rule and the releasing skill, on
my brief and my go. I then proposed making 4 the default for every aigent. Magnus: "When did you become the king of the
development process?" I took the terms out (main 70b5f049b), and the scripts stayed as they were.

**How to apply:** ask machine-manager for a place, and for when heavy work may run, and pass on nothing else of its
answers as terms. Never brief a haigent with a node count or other "terms" from it.
