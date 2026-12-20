---
name: feedback-topics-are-executive-summaries
description: "What goes on Magnus's topics is an executive summary of 5–10 lines; the detail stays in the design document or the helper's report, linked"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48a648eb-5113-4cf1-8120-e79dce054e26
  modified: 2026-12-18T14:45:00.000Z
---

On 2026-11-29 Magnus asked about two of compze-owner-rep's requests: "Theres a huge wall of text here. What is the executive summary?" (topic 21, faster no-op build), and "Please an executive summary instead of a doctorate" (topic 14, the SQLite design). Both requests copied the helpers' full reports: tables, every measurement, every check.

**Why:** he decides on the headline, what it buys, what it costs, and why it needs him. The evidence is for when he asks for it.

**How to apply:**
- A request is the decision and a recommendation in a headline, then 3–6 bullets: what it buys (one number), what it costs or risks, why it needs him.
- Measurements, tables and verification details stay in the design document or the commit. Link the path.
- When briefing a helper whose result goes to him, ask for a 5–8-line summary as well.
- **The headline is the recommendation, stated as one, in one short sentence:** "I recommend adding X to Compze."
  Never a question that reveals only at its end that I recommend yes: Magnus, 2026-12-18, topic
  4c97e1569f70407a9bf1d44beff0e5ef: "formulate it as a recommendation instead of as a question where you only tell me
  at the very end that you recommand that I answer yes". Context comes after, in bullets. On 2026-12-02 he missed two of my questions: one was the last bullet of a status post ("I don't remember
  seeing this question"), the other sat at the end of a three-clause headline ("I don't see a suggested action in
  there"). A question never rides on a status post: it gets a post of its own.
- **No table in a request, and no question made conditional on other topics.** 2026-12-14, the order-per-key study led
  with a table of measurements and ended on "Build it ..., once you have answered the two design questions on topics
  ...?": "There appears to be a suggestion hidden in there somewhere but no matter how many times I read the comment I
  just cannot see it". The findings go in a post or document of their own; the request says what he'd get, in words.
- **A proposal keeps what is apart from what I want, under a label each:** what we are talking about, the current
  behavior, what is bad about it, what I want to happen instead. 2026-12-20, topic
  469203e6c1a64c4c96015952be256468, a proposal of "two rules" for JSON keys that mixed today's behavior into each rule:
  "I have very little idea what here is a description of the current state and what is a description of what you want
  to change", "one stream of consciousness with no clear distinction". My reading of why it failed: it argued two
  general rules where the decision was one concrete property, `AttemptState.FailedTries`. Lead with the concrete case.

Related: [[feedback_route_what_needs_magnus_through_compze_owner_rep]]
