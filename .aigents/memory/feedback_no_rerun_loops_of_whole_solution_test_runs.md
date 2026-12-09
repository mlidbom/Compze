---
name: feedback_no_rerun_loops_of_whole_solution_test_runs
description: "Never loop reruns of whole-solution test runs on unchanged builds; since 2026-12-09 whole-suite runs go to CI (C-Verify-ReleaseCommit -Branch), not threadripper nor here; look at the load before a heavy run here"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 6be2c88a-5d10-4283-b8ed-0924885bc571
  modified: 2026-12-09T01:06:10.255Z
---

Never loop reruns of whole-solution test runs on unchanged builds: a rerun of one test started all ~34 test hosts each
time. Builds are capped at 8 nodes with -lowPriority by the DevScripts since 2026-11-29.

- **The whole suite runs in CI:** `C-Verify-ReleaseCommit -Branch <branch>` runs the whole matrix on GitHub, Windows
  included, and nothing on this machine or on threadripper. Since 2026-12-09 (Magnus, topic
  01ec891649c74fd494ea6e080aee1f5d: "Surely that hogs the machine, and adds wall time, for very little, if any, added
  security?") haigents run no full suite on threadripper or here, before a release or otherwise. Filtered local runs are
  fine.
- **Before any other heavy run here,** look at what loads the machine:
  `machine-stalls load-by-session` names the sessions keeping the processors busy.

**Why:** Magnus, 2026-11-29 ~02:25, forwarded by tooling-with-magnus: the machine sat at 85–94% for four hours, and
Compze's builds and tests were the largest single source (17–29% of all processor time). That night: 260 dotnet test
runs, 206 builds, about 12,000 MSBuild nodes. 48 of my own 51 runs were reruns on unchanged builds. Then on 2026-12-09
he stopped the threadripper full-suite runs that haigents made before releases out of habit from my briefs.

**How to apply:** no rerun loops; briefs say to verify with `C-Verify-ReleaseCommit -Branch`, never `C-Test -All` on
threadripper; look at the load before a heavy run here. Related: [[feedback_watch_ci_after_pushing]],
[[project_threadripper_runs_default_to_sqlite]].
