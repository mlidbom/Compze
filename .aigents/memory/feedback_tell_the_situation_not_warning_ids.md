---
name: feedback-tell-the-situation-not-warning-ids
description: "Never put an analyzer or warning ID such as VSTHRD002 or CA1001 to Magnus bare; tell the situation in plain words, what the warning objects to and why it fires here"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 236f3590-ccb7-4b4a-9d06-2847e3930bd2
  modified: 2026-12-05T03:59:58.094Z
---

When something needs Magnus's word, or reports to him, describe the situation, not the tool's identifier for it. An analyzer
ID such as VSTHRD002, CA5394 or CA1001 tells him nothing by itself.

**Why:** Magnus, 2026-12-05, on topic 1e4d8aa91ae14cc6a245309336387b5c, after I asked for a decision on "a VSTHRD002
suppression": "Please do not assume I know what something like VSTHRD002 means. Tell me the situation instead".

**How to apply:** say what the warning objects to in general, why it fires at this code, what I did or recommend, and the
alternatives. The ID may follow in parentheses, never stand in for the explanation. Applies to topics, reports and messages
that other aigents forward to him, such as those through compze-owner-rep ([[feedback-route-what-needs-magnus-through-compze-owner-rep]]).
