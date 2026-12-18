---
name: feedback_hand_written_test_values_over_generators
description: Test values are written by hand, never made by a reflection value generator; Magnus would never trust one (2026-12-18, serialization samples)
metadata:
  type: feedback
---

On 2026-12-18, on topic 7108f821f7374fefa55f8f910922da77, Cloyt's haigent proposed that Compze make serialization-sample
values itself, by reflection, with something in every member, and that Cloyt keep its own such value maker meanwhile.
Magnus: "If setting sane values manually is too much work then we don't test like this. A science experiment super
automagical value generator as the way to test is a recipe for disaster. I would never trust it." And: "Trival code
once. There is nothing wrong with 800 lines of trival code that is trivial to maintain that gives us good reliable test
coverage. I'll take that over some magical generator any day."

**Why:** hand-written values are read and trusted at a glance; a generator is machinery whose own bugs hide what the test
was meant to show, and it keeps needing special cases.

**How to apply:** write test and sample values by hand, however many lines that takes. Never propose, build or keep a
value generator (AutoFixture-like reflection filling members). A check may verify that hand-written values are complete,
such as naming a member no value fills, but never invent the values.
