---
name: feedback-name-the-guarantee-a-change-gives-up
description: "When a change weakens a guarantee about stored data (or any invariant Magnus holds), the headline names the guarantee given up, not the mechanism"
metadata:
  node_type: memory
  type: feedback
  originSessionId: d7de920f-244c-43d2-a951-9a0fab6c0ea8
  modified: 2026-12-01T09:40:14.879Z
---

On 2026-12-01 (System.Text.Json spike, topics 13 and 14), I described collection expressions behind an interface as
"written plain and read back as `List<T>`". That was the mechanism. Its consequence was a collection stored without its
`$type`, whose item type needed no mapping: an exception to Magnus's rule that every type written is mapped or stable.
He had to ask "So we silently throw the actual type away?". Later he said "This is not a small thing. This is how we can
be sure the data remains deserializable", and took the blame for not working out what I'd meant. The larger share was mine.

**Why:** he decides on consequences. A mechanism leaves him to derive the guarantee at stake, and in a hurry he won't.

**How to apply:**
- Before proposing or reporting a design, check it against the invariants he holds, such as "every type written is
  mapped or stable". Name any exception it makes as an exception.
- The headline says which guarantee is given up, and what that costs, in those words. The mechanism comes after.

Related: [[feedback-topics-are-executive-summaries]], [[project_pluggable_serializers_investigation]]
