---
name: exception-types-public-only-if-recoverable
description: Exception types are public only when consumer code can meaningfully catch and recover; bug-only exceptions stay internal
metadata: 
  node_type: memory
  type: feedback
  originSessionId: 587b74e0-4cbb-4977-99d3-58f780dfdb34
  modified: 2026-07-21T15:06:27.296Z
---

Magnus (2026-07-21), on whether the TeventStore exception family must be public: "A consumer must be able
to catch these — only if there is something sane that consumer code can do to recover from them. ... If
[they will only be thrown if the consumer code has a bug], I don't think they should be public. I
absolutely do not think all exception types should automatically be public."

**Why:** a public exception type is an invitation to catch it; catching a bug-signal exception is exactly
the defensive-coding/bug-hiding pattern the code standards ban. Publicity should mirror the recovery
contract, not the throw site's location.

**How to apply:** when deciding visibility for an exception type, ask: is there a sane recovery action for
a consumer (e.g. entity-not-found → 404)? Yes → public, pinned by a black-box spec asserting the throw.
No (only thrown on consumer/framework bugs) → internal. Related: [[jb-zero-tolerance-goal]], strategy rule
010-minimize-public-types-and-members.
