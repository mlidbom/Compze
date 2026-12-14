---
name: reference-starting-a-fable-haigent
description: "start_aigent takes no model; to start a Compze haigent on Fable (or another model), prepare its worktree with .claude/settings.local.json first and pass worktree"
metadata:
  node_type: memory
  type: reference
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-14T04:31:44.192Z
---

Peers' `start_aigent` has no model parameter (as of 2026-12-14). When Magnus asks for a Fable haigent, as on
2026-12-14 for the in-order-per-key design study:

1. `git -C C:/Dev/Compze worktree add -b <name> C:/Dev/Compze.worktrees/<name> origin/main`
2. in it: `sh .claude/attach-shared-claude-config.sessionstart-hook.sh`
3. write `{"model": "claude-fable-5-2"}` to its `.claude/settings.local.json` (git ignores it)
4. `start_aigent` with `worktree` set to that folder
5. check: `grep -ho '"model":"[^"]*"'` over the transcript in `~/.claude/projects/C--Dev-Compze-worktrees-<name>/`

The recipe is cloyt-architect's memory `a-fable-haigent-for-judging-what-should-exist` in the Cloyt repository.
