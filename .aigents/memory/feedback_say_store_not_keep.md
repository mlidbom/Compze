---
name: feedback-say-store-not-keep
description: "Write store (stores, stored), never keep, for data written to a database or a file: Magnus doesn't know what keep means in a programming context (2026-12-20)"
metadata:
  type: feedback
---

For data written to a database, a file or any other storage, write "store" (stores, stored), the standard term. Never
"keep", "keeps" or "kept".

Magnus, 2026-12-20, on the topic [What does "keep" mean](cloyt:topic?id=98173ebd889b4fa7b7ccdf745cbe4b09), about my
sentence "As it starts, it rewrites what it keeps": "Aigents use it constantly and I just don't know what you mean by it in
a programming context".

**Why:** "keep" says neither where nor for how long: a reader can't tell a stored row from a field in memory. Compze's own
doc comments and rules use it throughout, about 400 lines under `src/` by a rough count that day, which is where aigents
pick it up.

**How to apply:** in posts, documents, doc comments and commit messages. When touching a comment or rule that says "keep"
of stored data, reword it. On that topic I recommended adding "keep" to the vocabulary rule's banned terms: once that line
is there, this memory can go. My own reading of the scope: he objected to "keep" for storing, not to its other senses,
such as "keeps its stored name" or "keeps running".
