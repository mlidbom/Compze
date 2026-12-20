---
name: feedback-review-lists-come-in-small-groups
description: "A list Magnus must judge row by row, such as renames, comes in groups of about 10 with their context, one group at a time; 20 rows is already painful and 100 impossible (2026-12-20)"
metadata:
  type: feedback
  originSessionId: 2261d332-f701-4ba0-b230-0ac167939b9a
---

When Magnus has to decide each row of a list, split it into groups that share a context, about 10 rows each, and give
him one group at a time. Open each group with two or three lines on what the code is for, and say of each row what it
does.

Magnus, 2026-12-20, on the public renames in Compze, on the topic
[Finding and correcting strange/odd/non-standard/confusing naming in compze code.](cloyt:topic?id=c30c65eedc7d44f2a61da9a58d8b4b22):
"Can they be grouped in some way that makes for a clear context and reasonably bite size bits of work for me? I literally
cannot handle a table with a hundred renames at once. 20 is already painful probably..."

**Why:** he reads each row against what the symbol is for, which a long flat table doesn't give him.

**How to apply:** a sample table that he only reacts to as a whole may be longer. My own additions, which he has not
confirmed: decide the terms that recur across groups first, so that rows following from them can be marked as settled,
and open the next group only when he has answered the last. Which snames go to him at all:
[[feedback-name-reviews-are-for-public-api-only]].
