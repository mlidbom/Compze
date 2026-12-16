---
name: reference-starting-a-fable-haigent
description: "Never pin a haigent's model in its worktree's .claude/settings.local.json; give the start its model option; how a haigent starts (begin_piece_of_work, then cloyt-command pieces-of-work begin)"
metadata:
  node_type: memory
  type: reference
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-16T02:44:36.136Z
---

Peers' `start_aigent` had no model parameter on 2026-12-14. For the Fable haigent Magnus asked for
(in-order-per-key-design-study), I pinned Fable by writing `{"model": "claude-fable-5-2"}` to its worktree's
`.claude/settings.local.json`, following cloyt-architect's memory `a-fable-haigent-for-judging-what-should-exist`.

The same day cloyt-owner-rep deleted that pin on Magnus's go (Cloyt topic 1d8e1552c7ad428db377cb45b8ec5ea0, "Settings pin
fable?"). The haigent had stopped at the account's Fable limit, and the pin would put it back on Fable at every start,
whatever model Magnus chose for it.

**How to apply:** don't pin a model by that file. Give the start its model (and effort), in the harness's own terms. A
resume keeps the conversation's model. The harness is Magnus's Cloyt setting: name one only where he asked for it, such
as Claude for a design haigent while the setting says Codex.

How a haigent starts has moved twice:
- `start_aigent` was replaced by Peers' `begin_piece_of_work` with `start_haigent` on 2026-12-15 (its options `model`,
  `effort`, `agentCli`).
- From Cloyt's next publish after 2026-12-16 it is `cloyt-command pieces-of-work begin <name> --task-file <file>
  --under <parent-pow-id> | --root-of <fproj> --new-worktree <worktree> --start-haigent --delegator $CLOYT_AIGENT`,
  with `--topic <full-id>` repeated, and `--harness` only where Magnus asked for one (aigents-commands-speak-the-domain).
  Its `--help` names the model and effort options. Repeating the same command after a lost reply admits the brief once.
