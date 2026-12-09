---
name: jb-zero-tolerance-goal
description: "Standing goal — zero jb inspectcode findings solution-wide; obey, suppress-with-rationale, or otherwise eliminate every finding"
metadata: 
  node_type: memory
  type: project
  originSessionId: 587b74e0-4cbb-4977-99d3-58f780dfdb34
  modified: 2026-07-21T15:06:21.764Z
---

Magnus declared (2026-07-21, during the visibility sweep on branch restructure-and-separation-of-internal):
the eventual goal is **0 findings from the full-solution jb inspectcode sweep**. "We obey them, or suppress
them, or do something else to get rid of them." Rationale: only a zero-tolerance baseline makes new findings
instantly visible and cheap to respond to.

**Why:** an inspection list with hundreds of accepted findings hides every new one; zero baseline = every
new finding is signal.

**How to apply:** when working through inspection findings, don't leave "acceptable noise" — each finding
gets one of: fix, suppression with same-line rationale (per the warnings policy rule), or a structural
change that removes it. Related: [[exception-types-public-only-if-recoverable]], the periodic sweep ritual,
and the warnings policy rule (080-warnings-policy).

Known non-actionable noise identified in the 2026-07-21 sweep, still to be driven to zero eventually:
951 Html.Obsolete (Website markup), 502 InconsistentNaming (headless engine fails to recognize spec classes
as test types — Rider's live daemon handles them; needs a settings-encoded fix or suppression strategy).
