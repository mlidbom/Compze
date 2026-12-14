---
name: reference-starting-a-fable-haigent
description: "Never pin a haigent's model in its worktree's .claude/settings.local.json; use start_aigent's model option once it has one, else ask cloyt-owner-rep how"
metadata:
  node_type: memory
  type: reference
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-14T07:07:21.950Z
---

Peers' `start_aigent` had no model parameter on 2026-12-14. For the Fable haigent Magnus asked for
(in-order-per-key-design-study), I pinned Fable by writing `{"model": "claude-fable-5-2"}` to its worktree's
`.claude/settings.local.json`, following cloyt-architect's memory `a-fable-haigent-for-judging-what-should-exist`.

The same day cloyt-owner-rep deleted that pin on Magnus's go (Cloyt topic 1d8e1552c7ad428db377cb45b8ec5ea0, "Settings pin
fable?"). The haigent had stopped at the account's Fable limit, and the pin would put it back on Fable at every start,
whatever model Magnus chose for it.

**How to apply:** don't pin a model by that file. Give `start_aigent` its `model` (and `effort`), in the harness's own
terms, for the first start: the option exists since later on 2026-12-14. A resume keeps the conversation's model.
