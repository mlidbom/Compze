---
name: big-changes-step-by-step
description: "Build a big change step by step, in separate commits that each compile and work, committed as you go; never one huge uncommitted change"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 173de554-4bae-4798-bfb4-85e9ae98877c
  modified: 2026-11-27T07:13:04.958Z
---

Magnus, 2026-11-27, seeing increment 1 of the durable-multi-step-work design (handler cancellation and a stop that
lets go) uncommitted as one 43-file change: "Big changes like this I really want step by step if possible." Asked
what he meant: "Separate commits that all compile and work?", then: "Then go ahead and commit as you go :)".

**Why:** one huge change is hard for him to review, and the history loses the steps' reasons.

**How to apply:**
- Cut a change into steps that each make sense alone, such as the handlers taking a token, then the senders passing
  one, then the stop using it.
- Each step compiles (`C-Build`, 0 warnings) and passes the specifications it touches before its commit. The full suite
  runs on the increment's last step.
- Commit and push each step as it is done, not at the end. See [[feedback-push-work-branches-as-you-go]].
- A step that needs an intermediate state of a file later steps change again, such as passing
  `CancellationToken.None` until callers have a token, is fine.
