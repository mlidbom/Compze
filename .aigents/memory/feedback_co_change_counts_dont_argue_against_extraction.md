---
name: feedback-co-change-counts-dont-argue-against-extraction
description: "How often a library changes together with Compze's code across today's internal boundary is no argument for keeping it in Compze: that's circular (Magnus 2026-12-19, on Compze.Sql)"
metadata:
  type: feedback
---

When weighing whether a library leaves Compze for an fproj of its own, don't recommend keeping it because it changes
together with the code that uses it. Across an internal boundary, using another sproj's internals costs nothing, so
features put what they need into the library freely; the rate measures today's boundary, not the one a move would draw.

Magnus, 2026-12-19, on topic a1f64d4566d448f6b6b91e16204b414f, after I recommended keeping Compze.Sql in Compze because
it had changed together with Tessaging and the stores 30 times since November: "That's circular thinking IMO. The
entaglements stay because it is in the fproj and it stays in the fproj because of the entaglements".

**Why:** the extraction is what draws the boundary; a published API is what makes both sides settle. Every move so far,
DbPool's, DI's and the type identifiers', accepted that a change spanning both becomes two releases.

**How to apply:** count the shared changes as a cost to plan for, broken down by what they were, never as a reason to
wait. See `dev_docs/sql-coupling-inventory.md`.
