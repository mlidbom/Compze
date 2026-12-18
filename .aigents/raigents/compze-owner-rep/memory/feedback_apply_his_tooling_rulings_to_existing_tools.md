---
name: feedback_apply_his_tooling_rulings_to_existing_tools
description: "A ruling of Magnus against a kind of tool covers the tools of that kind already built; weigh each against it at once, never keep or improve one as \"my dev tool\" (2026-12-18, the consumer check)"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-18T18:45:28.036Z
---

On 2026-12-18, on topic f1e02dc5971044fb92d4e5c264ea817a, Magnus was angry to find C-Find-ConsumersTheReleaseMayBreak
alive and being sped up: "I could have sworn that I made it very very clear that we would NOT build any such tools ...
we are AGAIN spending our time fixing absurdly complex binary inspection tools instead of developing compze". I had it
built on 2026-12-11; his ruling against such tools came on 2026-12-12 (the binding check,
[[feedback_weigh_prevention_tooling_against_incident_frequency]]), and I never applied it to this one. On 2026-12-18 I
even recommended making it faster, calling it "a development tool, so it's mine", and he said "ok. go" on that framing.

**Why:** a ruling about a kind of tool is about what the fproj spends its time on; a tool of that kind built before the
ruling costs the same as one built after.

**How to apply:** when Magnus rules against a kind of tool, list the existing tools of that kind and recommend removing
them in the same turn. Before recommending work on any release or check tool, weigh it against that ruling first: what
it caught, how often, and what it costs. "Development tools are mine" never exempts a tool from his rulings.

**Since then:** he removed the role line that made development tools mine, and the rule 110 that held them as Claude's,
Hyper-V grant included. A new tool, check, gate or machine setup goes to him first, with what it brings and what it
costs: "Just ask me and odds are 95% I say yes. As long as you are not creating some science fiction experiment that is
absurdly complex and costs many times as much as it brings benefit" (same topic, 2026-12-18).
