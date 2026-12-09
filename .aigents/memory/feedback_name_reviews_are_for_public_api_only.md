---
name: feedback-name-reviews-are-for-public-api-only
description: "Put only public API names to Magnus for review, each explained; names of internal types and members, and of specifications, are approved without asking"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 1bb7d0a6-da62-4616-b7cb-58cccdb3ff3e
  modified: 2026-11-24T17:07:11.314Z
---

Names put to Magnus for his pass over names are public API only: types and members a consumer can compile against. Each
one comes with what it is, not just its name. Names under `_internal`/`_private`, other internal members, and
specification code are approved without asking.

**Why:** Magnus, 2026-11-24, on a list of internal names from the SQLite/MySQL commit-as-the-decision fix: "Are any of
those public API? If not approved. If yes, give me only those to look at and explain what they are, don't just name
them."

**How to apply:** before adding a naming item to the unanswered list, keep only public names, and write a line on what
each is and does. With none public, add no item and mention the internal names in the report at most.
