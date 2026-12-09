---
name: standing-approvals-dbpool-service-and-superseded-ci-runs
description: "Magnus's standing approvals of 2026-12-04 - keep the DbPool service updated on his machines, and cancel our own superseded CI runs - without asking each time"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48a648eb-5113-4cf1-8120-e79dce054e26
  modified: 2026-12-04T19:08:13.549Z
---

Two standing approvals Magnus gave on 2026-12-04, so neither needs his word again:

- **The DbPool service on his machines (the workstation and threadripper):** "You have standing permission to get the dbpool
  service properly updated on my local machines" (topic c0a3fb0a93b34a2ebc934b31be203a2b). Upgrading it, restarting it, and
  replacing how it is started, such as his hand-made logon task with `compze-dbpool-service install-logon-task`.
- **Cancelling Compze CI runs that a newer push has superseded:** "yes. Standing approval given." (topic
  52a81d1d62814429958fc0b92236bdce). Work branches only; never main's runs or a release's.

**Why:** both are routine upkeep that otherwise waited on him; the project rule against changing external environments
(GitHub included) would have required his word each time.

**How to apply:** do them without asking, and say what was done in the report. Update the service with Compze's
`C-Update-InstalledDbPoolService -Version <v>` (from schema-lending's b4a72d791 on), which waits until no test of any
machine is connected; on threadripper run its file in an elevated session (`New-SessionOnThreadripper`, then
`Invoke-Command -FilePath`). Never end other sessions' `wsmprovhost` processes there to clear an orphan of yours. Anything beyond them, such as other GitHub
changes, still needs his word. Related: [[route-what-needs-magnus-through-compze-owner-rep]].
