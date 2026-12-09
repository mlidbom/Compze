---
name: feedback_watch_ci_after_pushing
description: "Run CI on a branch when its results are needed, and then read them: locally the default combination uses one DI container, CI runs every one, and a [PCT] specification can fail only there. Since 2026-12-05 a push to a work branch starts no CI."
metadata:
  node_type: memory
  type: feedback
  originSessionId: 8637568c-7b58-4dd1-b55c-939a38c15f2a
  modified: 2026-12-05T04:48:55.899Z
---

**Since 2026-12-05 CI runs on a push to main only.** On a work branch, start it when its results are needed:
`gh workflow run ci.yml --repo mlidbom/Compze --ref <branch>`. Magnus, topic 2584f97bd5a84eb18a9f133d6dcb08b9: "If you
do not want and need the CI results, do not check them, it is total waste". A full run of every push of seven active
branches had filled all of GitHub's runners.

Results are needed before a release (the gate requires a passed run of the exact SHA), and after a code change that the
local default combination can't test, such as one touching what the DI containers, persistence layers or transports do.
Then read the run (`gh run view <id> --log-failed`) before reporting the work done.

**Why:** on 2026-11-18 every CI run of the taggregate spike failed for seven hours on one specification, only with
DryIoc, while every local run passed: the local default combination (`SqliteMemory:Microsoft:Newtonsoft:AspNetCore`)
uses only Microsoft's container, and CI runs every DI container, persistence layer and transport. I looked at CI only
when about to ask for the release (defect D13 in the end review's consolidation).

**How to apply:** to reproduce a CI-only failure locally: `C-Test -Combinations '<combination>' -Filter
"FullyQualifiedName~<area>"`. A new run of a branch cancels its earlier run still under way: while a release commit's
run is going, don't start another on that branch.
See also [[project_taggregate_store_spike]].
