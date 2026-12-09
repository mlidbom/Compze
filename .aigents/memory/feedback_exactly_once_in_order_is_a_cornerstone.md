---
name: exactly-once-in-order-is-a-cornerstone
description: "Compze guarantees per-peer-pair exactly-once IN-ORDER delivery; verify any messaging-machinery design against it BEFORE implementing — guarantees must hold by construction, never by incidental atomicity"
metadata: 
  node_type: memory
  type: feedback
  originSessionId: 08437c35-0c14-45a0-ab61-85b2d832f629
  modified: 2026-11-15T05:47:37.878Z
---

Magnus (2026-07-16, retracting the route-at-delivery tommand design he had approved): "One of the
fundamental differences with Compze is that we put reliability, predictability, and maintainability FIRST...
we guarantee not just exactly once, but, on a peer<>peer basis, exactly once IN-ORDER. As long as a message
does not permanently fail handling in the receiving endpoint, order is guaranteed with the default settings."

**Why:** The guarantee's foundation is structural: every tessage between a sender and a receiver rides that
pair's SINGLE ordered, receiver-deduped delivery stream (bound dispatching rows + head-of-line per-connection
stream + per-endpoint inbox dedup). Route-at-delivery looked elegant and even survived my ordering analysis —
but it broke exactly-once across handler replacement (receiver dedup is per endpoint; a
delivered-but-not-yet-marked tommand could be re-handled by a successor endpoint), and its ordering held only
through incidental lock-scope atomicity, not by construction.

**How to apply:**
- Before implementing ANY change to Tessaging's delivery machinery (outbox, streams, routing, fan-out),
  explicitly walk the per-pair exactly-once in-order guarantee through the new design — including
  crash/mark-failure windows and handler-replacement topologies — and put the analysis in the report.
- "Holds by construction" is the bar; "holds because these two operations happen to share a monitor" is a
  defect even when technically true. If a guarantee rests on such an invariant anyway, pin it with a
  load-bearing comment at the site (see TessagingRouter.ConnectAsync).
- Flexibility features (successor auto-takeover, late binding) never outrank the guarantees; when they
  conflict, the guarantee wins and the feature becomes an explicit administrative act.

This happened in the durable-peer-topology effort: the ⚖ retraction is recorded in
`src/Compze.Tessaging/dev_docs/DONE/durable-peer-topology.md`.