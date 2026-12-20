---
name: feedback-tabular-data-in-columns-not-json
description: "Compze stores its own flat values in typed SQL columns, never as a JSON text \"for convenience\"; JSON is for consumers' types only (Magnus 2026-12-20)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 364ff959-b328-499e-9d6a-32108c63f3f4
  modified: 2026-12-20T16:42:27.589Z
---

Store tabular data in columns, not JSON. When Compze stores values of its own, a row of flat values, such as an
at-least-once tommand's attempt or the tommand runner's ownership, each value gets a typed column. JSON in a text column
is for consumers' types, through Compze's serializer, and for files where there is no database.

**Why:** Magnus, 2026-12-20, on the topic he renamed "Store tabular data in columns, not json" (469203e6c1a64c4c96015952be256468):
"Why is something that you even call 'a row' that looks extremely much like exactly a simple row for a table, stored as
json at all?" A JSON key is a property's sname, so a rename silently breaks stored rows, SQL can't see the values, and
the 2026-12-04 `TommandAttempts` JSON stored five values the inbox's columns already held. Compze 0.89.0-alpha moved
both such tables to columns.

**How to apply:** design new storage of Compze's own values as columns from the start, with literal column spellings.
His one counter-argument, a history that grows with each attempt, would be a child table or, by judgement, a JSON list.
See also [[feedback-one-off-conversions-for-cloyt-only-data]].
