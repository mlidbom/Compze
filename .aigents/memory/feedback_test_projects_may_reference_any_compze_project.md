---
name: feedback-test-projects-may-reference-any-compze-project
description: Adding a reference to any Compze project from a test project is always fine — never pick a worse test tool to avoid one
metadata:
  node_type: memory
  type: feedback
  originSessionId: c5be6bb1-8266-456c-8b8a-91649501d0c2
  modified: 2026-11-06T04:56:21.860Z
---

Never hesitate to add a reference to a Compze project (e.g. `Compze.Threading.Testing` for `IThreadGate` /
`TestingTaskRunner`) in a test project. Choose the best test tool; the reference costs nothing worth avoiding
(add the `ProjectReference`, or the `PackageReference` for one of another fproj's).

**Why:** 2026-11-06 I wrote a `SimpleObservable` concurrency spec with `TaskCompletionSource` instead of the
house `IThreadGate`, to avoid adding a reference to `Compze.Internals.SystemCE.Tests`. Magnus: "You
never need to fear adding references to compze projects in test projects" — and had me switch to the gate.

**How to apply:** when the test conventions name a tool (IThreadGate for concurrency timing, TestingTaskRunner
for background work), use it, adding the reference if missing. Only deviate if the tool is genuinely worse for
the test at hand.
