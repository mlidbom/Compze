---
name: feedback-one-off-conversions-for-cloyt-only-data
description: "when a stored-data break affects only Cloyt's rows, Compze builds no conversion support; walk cloyt-head through a one-off script instead (Magnus 2026-12-20)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 364ff959-b328-499e-9d6a-32108c63f3f4
  modified: 2026-12-20T16:42:32.397Z
---

When a change breaks stored data that only Cloyt has, Compze carries no conversion code. Magnus, 2026-12-20, on the
topic "Tommand runner ownership: columns instead of JSON": "This is a one time migration thing that applies to only
Cloyt? If so I say build no support. Talk to cloyt-head and walk them through doing a one-off conversion".

**Why:** conversion code in Compze stays in the library for every consumer, for a format only one consumer ever had.

**How to apply:**
- Find which consumers have rows first: grep Cloyt, JAStudio and Deskmancer for the feature's types.
- Cloyt runs one-off PostgreSQL scripts in its endpoint's `OnClaimed` work, after Compze has opened the inbox and before
  handling starts. So a new shape must not be read by anything that runs before then, such as through a new table name.
- Give cloyt-head plain PostgreSQL with no transaction control, rehearsed on temporary tables of the old shape, and a
  query that shows what it will convert on Cloyt's backups. The changelog entry still says what breaks.
See also [[feedback-tabular-data-in-columns-not-json]].
