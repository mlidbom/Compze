---
name: feedback-a-done-topic-only-when-every-child-pow-is-merged
description: "A DONE topic only when nothing is left: my own branch has nothing main lacks and no work is waiting, and as a coordinator every child pow too, checked with cloyt-command pows show (Magnus 2026-12-20 renamed two such topics)"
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

**It holds for a haigent's own pow too.** The same day the child's haigent, data-migrations-store-migrators, opened
[DONE: data-migrations-store-migrators](cloyt:topic?id=08acedfd647c4ba4a4a20336b3d6a27d) with its `C-Create-Project`
fix still waiting for compze-head's go, listed in it as "waiting to reach main". Magnus then gave it new work on
another topic. He renamed it "Not actually DONE" and wrote: "Please create a new DONE topic when you are actually done and
can be archived". A pow that can be archived has its branch on main and no work promised: a step waiting for a go, a
release or another aigent's change is not done.
