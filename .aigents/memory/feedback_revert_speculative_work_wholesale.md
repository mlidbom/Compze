---
name: feedback-revert-speculative-work-wholesale
description: "When reverting speculative changes, restore wholesale to the known-good revision — do not propose keeping \"improvements\" from the reverted commits."
metadata: 
  node_type: memory
  type: feedback
  originSessionId: 900e9517-ee3d-4c36-8713-4934bf8bdf5f
  modified: 2026-07-20T06:21:39.255Z
---

When Magnus decides speculative work was chasing the wrong problem and wants it reverted, revert **wholesale
to the last known-good revision**. Do not propose carve-outs — "keep this one-line field fix", "keep this
timeout, its rationale just changes" — even when each carve-out is defensible on its own merits.

**Why:** the value he is buying is a state he can *trust without reasoning about a delta*. His words:
"I do not want to have to try to reason about what exactly changed here. I want all trace of <commits> gone."
A revert with three kept improvements is not a restoration of a known-good state; it is a new, unvalidated
state that merely resembles one. Every carve-out re-imports the burden the revert exists to remove.

**How to apply:**
- Identify the last revision before the suspect work touched the files, and restore those files byte-identical
  to it. Verify with an empty `git diff <rev> -- <paths>` and a residue grep, and say so.
- The only thing that survives is what he *explicitly* names as the real fix.
- If something from the reverted commits genuinely cannot be removed (a helper that later, unrelated commits
  took a dependency on), **do not silently keep it** — surface it as a named exception with the blocking
  consumers, and offer to remove it another way.
- Do not "improve" the restored values either. Restoring a lease of 65s that ran clean for months beats
  theorizing that 5 minutes is safer — see [[feedback-magnus-debugging-observations-are-load-bearing]].

Related: [[project-dbpool-heartbeat-reversion]].
