---
name: never-collapse-fine-grained-namespaces
description: Magnus reverted my sweep that moved the tessage type hierarchy into the root Tessaging namespace — fine-grained purposeful namespaces must survive restructuring sweeps
metadata: 
  node_type: memory
  type: feedback
  originSessionId: 587b74e0-4cbb-4977-99d3-58f780dfdb34
  modified: 2026-07-20T17:49:46.974Z
---

During the namespace-flattening sweep (dropping `.Abstractions`) I moved the tessage type hierarchy into the root `Compze.Tessaging` namespace. Magnus reverted it into `Compze.Tessaging.TessageTypes` (commit 740ece183): "when a vital part of the goal is to create finer grained namespaces so that the code can be easily browsed, do NOT remove fine grained namespaces with well defined purposes and plop everything into the root namespace."

**Why:** Deep, browsable namespace hierarchies are a stated goal of the code standards (cater to the human mind). A flattening sweep whose purpose is removing ONE stale segment must not also dissolve purposeful grouping segments as collateral.

**How to apply:** When a sweep rewrites namespaces, treat each existing sub-namespace as deliberate grouping to preserve (or improve into a better-named group) — never merge it upward unless that merge is itself the requested change. A complex family of related types (like the tessage type interface hierarchy) is exactly what deserves its own dedicated namespace. See [[structure-strategy-effort]].
