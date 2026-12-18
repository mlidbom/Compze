---
name: briefs-say-no-commits-on-main-during-a-freeze
description: "Every Compze brief says to commit nothing on main, memories included, unless the haigent holds the release freeze; a memory commit moved main under a verified release twice (2026-12-11, 2026-12-18)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-18T14:43:12.592Z
---

Every brief I write for a Compze haigent says: **commit nothing on main, memories included, unless you hold the release
freeze; commit memory changes on your branch, and they reach main with your merge.** I keep to it myself: my own memory
and role commits wait while a haigent holds the freeze.

**Why:** the user-level rule says to commit a memory on main and push. When a haigent does that while another holds the
freeze, main moves under the holder's verified commit, and its fast-forward fails. It happened with e3bdc18ee on
2026-12-11 and with b0b7c6478 on 2026-12-18.

**How to apply:** put the sentence in the "Work" or "How it releases" part of each brief. When it happens anyway, the
freeze holder merges origin/main and I run `C-Verify-ReleaseCommit` again. CI ignores `.aigents/**`, and its coverage
accepts an ancestor that is the same to CI, so no new CI run is needed. See [[release-freeze]].
