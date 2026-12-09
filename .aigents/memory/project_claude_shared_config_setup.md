---
name: claude-shared-config-setup
description: ".claude-shared catalog (a WORKTREE of one clone per machine since 2026-11-19, no longer a submodule) + .claude/ selection symlinks — consumers, sync scripts, verified behaviors, Windows requirements, pending follow-ups"
metadata: 
  node_type: memory
  type: project
  originSessionId: bb1c674c-c038-4f14-acab-6d1accd13823
  modified: 2026-11-09T07:53:31.074Z
---

Shared Claude config ships at `.claude-shared/` (upstream: `copilot-code-standards-and-instructions` on GitHub — **rename pending**, deferred deliberately). Consumers: **Compze, Deskmancer (= the former VDGS), JAStudio**, each with worktrees (CompzeWT1, DeskmancerWT1/WT2, JAStudio.worktrees/worktree_1); `C:\Dev\bak\Vantage*` are backups, ignore.

**Since 2026-11-19 the catalog is no submodule:** each machine has one clone, `~/.claude/.claude-shared`, and every consuming checkout's `.claude-shared` is a gitignored git worktree of it, on a branch `checkout/<the checkout's path>`, which the session-start hook creates and fast-forwards. Nothing in the consuming repositories records a catalog commit. Why (Magnus, 2026-11-19): moving the submodule's pointer was a commit in every repository with every pull (15–31 each that November), and the rules "should ALWAYS be the latest, never what an old commit in the parent happened to point at". It was a submodule from 2026-11-09, and a subtree before that, dropped because `git subtree split` segfaulted on Windows, recursing one msys2-bash stack frame per commit.

**Design:** the scripts stay IN the catalog (`git-scripts/pull.sh`, `push.sh [--message]`, `catalog-checkouts.sh`; the verifiers take the consuming checkout to be the folder `.claude-shared` is in). Only one file is per-consumer: `.claude/attach-shared-claude-config.sessionstart-hook.sh` (copy of the catalog's `git-scripts/copy-into-consuming-repository/` file), which clones the machine clone when the machine has none and hands over to its `sessionstart-hook.sh`. A branch from before 2026-11-19 still mounts the submodule until it takes main's commit that removes it; the catalog README says what happens meanwhile. Compze extra: `C-Verify-ClaudeConfigSymlinks` says to run that hook when `.claude-shared` is missing.

Projects select parts by symlinking into `.claude/rules/` and `.claude/skills/`. Compze has NO root CLAUDE.md — `.claude/rules/` replaces it (shared standards in `01-universal-shared`, local always-on rules in `02-universal-local/`, conditional in `path-scoped/`); mechanism documented in `.claude/rules/README.txt` + `.claude-shared/README.md`. What's NOT derivable from the repo:

**Empirically verified 2026-06-12 (undocumented in Claude Code docs):**
- A symlinked skill directory under `.claude/skills/` IS discovered and listed in fresh sessions (docs only document symlink support for rules, not skills) — but ONLY flat: `skills/<grouping-folder>/<skill>/` is invisible at session start (discovery is one folder level deep), and the FOLDER name overrides the SKILL.md frontmatter `name:`, so the link folder's name IS the skill's name. **Convention (Magnus's pick): shared skills link flat with a `shared-` prefix on the link name** — IDEs don't show symlink-ness, so the prefix is the visible marker, and deliberately renames the skill (`shared-team-review-…`) marking it at invocation time too. Catalog keeps canonical unprefixed folder names. Rules tolerate grouping folders freely (`rules/01-universal-shared` + `rules/path-scoped/01-shared/`).
- Path-scoped rules reached via symlink fire correctly: `paths:` globs match against the *project's* file paths, and the harness injects the rule when a matching file is read. Rules created mid-session are also picked up.
- A mid-session system-reminder may register a just-created nested skill — that's a live-rescan quirk; only fresh-session discovery (`claude -p` probe) tells the truth.
- Git for Windows normalizes symlink target text to forward slashes in the stored blob even when created with backslashes — links stay Linux-portable.

**Gotchas:** compare blob hashes, not working-tree bytes (autocrlf=true makes `cmp` lie). `git worktree remove` of a consuming worktree deletes its catalog worktree, uncommitted catalog edits included, without asking: commit them first (commits survive on its branch in the machine clone).

**Machine state:** `core.symlinks=true` is set repo-local in Compze, JAStudio, Deskmancer. Windows Developer Mode is on (symlink creation works unelevated).

**User-rules reconciliation DONE 2026-06-12:** the catalog is the single home for code/collaboration standards; user level holds only personal style + machine tooling; the where-to-store-lessons rule encodes this routing.

**Pending follow-ups:**
- Rename the upstream repo (separate step, all consumers at once; GitHub redirects, so not coupled).