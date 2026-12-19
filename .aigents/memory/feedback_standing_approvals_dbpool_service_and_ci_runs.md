---
name: standing-approvals-dbpool-service-and-superseded-ci-runs
description: "Magnus's standing approval of 2026-12-04 to cancel our own superseded CI runs on work branches without asking; the DbPool service's approval is dbpool-head's since 2026-12-19"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48a648eb-5113-4cf1-8120-e79dce054e26
  modified: 2026-12-19T08:30:00.000Z
---

**Cancelling Compze CI runs that a newer push has superseded** needs no word from Magnus: "yes. Standing approval given."
(2026-12-04, topic 52a81d1d62814429958fc0b92236bdce). It covers work branches only, never main's runs or a release's.

**Why:** routine upkeep that otherwise waited on him; the rule against changing external environments (GitHub included)
would have required his word each time.

**How to apply:** cancel them without asking, and say so in the report. Other GitHub changes still need his word.

The other approval given the same day, to keep the DbPool service updated on Magnus's machines (topic
c0a3fb0a93b34a2ebc934b31be203a2b), belongs to Compze.DbPool: since 2026-12-19 dbpool-head owns that fproj, and its rule
"Building, testing and releasing DbPool" carries the approval. A Compze aigent that needs the service upgraded asks
dbpool-head. Related: [[dbpool-moves-to-its-own-fproj]].
