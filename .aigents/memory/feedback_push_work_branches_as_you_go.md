---
name: feedback-push-work-branches-as-you-go
description: "Push every branch you work on to origin as you commit, experiments and spikes included, so no work exists only on this machine"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 8637568c-7b58-4dd1-b55c-939a38c15f2a
  modified: 2026-11-16T16:06:30.280Z
---

Push the branches you work on to origin as you go, after each commit or increment, including exploratory and
experiment branches, not only at the end.

**Why:** Magnus, 2026-11-16: "Push the branches you work on. I'm a paranoid sob and don't want to lose any work if my
machine burns :)". Earlier that day nine experiment branches had existed only locally until he asked.

**How to apply:** set an upstream on a new branch's first push (`git push -u origin <branch>`), and push after each
commit. Before deleting a worktree, check that its branch has nothing unpushed. Related: [[project-taggregate-store-spike]].
