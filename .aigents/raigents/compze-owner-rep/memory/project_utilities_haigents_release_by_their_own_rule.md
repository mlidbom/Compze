---
name: project_utilities_haigents_release_by_their_own_rule
description: "a haigent in Compze.Utilities can't load the releasing-compze-packages skill (it lives in Compze's .claude/skills); its brief points at Utilities' own rule \"Building, testing and releasing\""
metadata:
  node_type: memory
  type: project
  originSessionId: 78ec2914-e65c-4685-8ff9-0318d7b36a2e
  modified: 2026-12-10T12:04:00.685Z
---

The `releasing-compze-packages` skill lives in Compze's `.claude/skills` and describes Compze's flow; a haigent working in
a Compze.Utilities worktree can't load it. Compze.Utilities has its own rule, "Building, testing and releasing", which a
family release by its tag follows. systemce-try-parse-invariant reported it on 2026-12-10, after my brief told it to
load the skill.

**Why:** a brief that names a skill the haigent can't load costs it a detour and leaves it guessing which flow applies.

**How to apply:** in a brief for a Compze.Utilities haigent, point at Utilities' rule "Building, testing and releasing";
name `releasing-compze-packages` only for the Compze part of its work. Compze.DbPool is the same: its rule is
`.claude/rules/02-dbpool/020-build-test-and-release.md`; Utilities' is `.claude/rules/02-compze-utilities/020-build-test-and-release.md`. See [[project_compze_owner_rep_owns_dbpool_after_the_move]].
