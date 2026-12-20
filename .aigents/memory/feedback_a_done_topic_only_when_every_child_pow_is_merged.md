---
name: feedback-a-done-topic-only-when-every-child-pow-is-merged
description: "Before opening a DONE topic as the coordinator of child pows, check each child with cloyt-command pows show: none under way, no branch with commits main lacks (Magnus 2026-12-20, who renamed my topic 'Not quite DONE')"
metadata:
  type: feedback
---

A coordinator opens its `DONE:` topic only when every pow under its own has nothing left: archived, or with a branch that
has nothing main lacks. Check with `cloyt-command pows show <own pow>` and then each child, not from the haigents' reports.

On 2026-12-20 I opened [DONE: serialized-data-migration-tooling](cloyt:topic?id=5ffe93018552400c8267450027ecc80a) when the
seven steps of the data migrations were released. The child pow data-migrations-store-migrators was still under way, with
a side change of 36 lines not on main, which its haigent had told me of, and with new work Magnus had given it on another
topic, which I hadn't heard of. Magnus: "This is marked as done but a child pow is still working and has unmerged
changes... What is the status?", and then "I'll await a new Done topic when really done". He renamed the topic "Not
quite DONE".

**Why:** he reads a `DONE:` topic as "nothing of this is still moving", and looks at the pows, which showed otherwise.

**How to apply:** my reading, not his words: a haigent's "one more change of mine reaches main later" is work under my
pow, and belongs in the count. A child pow can also get new work from Magnus directly, so ask each child's haigent what
it still has before opening the topic.
