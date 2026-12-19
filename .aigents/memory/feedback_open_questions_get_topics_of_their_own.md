---
name: feedback-open-questions-get-topics-of-their-own
description: "Each significant open question, and each defect or regression found, goes to Magnus as a topic of its own, not only into a document, a report's list or a comment on another topic; a post never points him to a document for what he must know or answer (Magnus 2026-12-02, 2026-12-14)."
metadata:
  node_type: memory
  type: feedback
  originSessionId: ec8451f0-ae6d-4751-9d66-499eb7898788
  modified: 2026-12-19T14:04:11.405Z
---

When work turns up significant questions that need addressing, such as a design caveat or a limit that someone must
decide about, each one gets a topic of its own, with what it is, what I recommend and what his answer sets in motion.
Recording them in a todo document or listing them as bullets in a report is not enough.

Magnus, 2026-12-02, in the tcp-protocol hsession, after I had listed three caveats of the rebuilt transport as bullets
and written that I would record them in the todo document: "Create individual topic for any significant questions
that need adressing please. Documents go forgotten, the topics I will get around to."

The same holds for a defect or regression found: Magnus, 2026-12-14, after compze-owner-rep had posted the cause of
0.53's lost asynchrony as a comment on the release's report topic: "When something like this is found, please make sure
to create a topic for it, I don't want it just as a comment on something else."

Nor does a post point him to a document for what he must know or answer: Magnus, 2026-12-14, in the
typermedia-tommand-validation hsession, after I had ended a post with "It is in the proposal as an open decision of
its own": "Odds are close to 100% that I will never read that document. Keep things I need to know and respond to in
the topics. On executive summary level."

Nor does a new question go on a topic already open, even the topic it came from, nor at the end of a report there: Magnus,
2026-12-19, in the extracting-type-identifiers hsession, after I had asked three times running at the end of a status post on
the overview topic, "Again. I beg you. New questions on new topics". Each new question gets a new topic, with `from_topic`
linking it to where it came up; a post on the old topic, if any, only points to it.

**Why:** he works through his topics, and does not come back to documents. A design document is the aigent's own
working record.

**How to apply:** the document may still describe the question, for whoever reads the code later. The topic is what
puts it to him. Link each to the topic of the work it came from ([[feedback_link_related_topics]]). My own reading of
the scope: this is for questions that need a decision or an action, not for every observation. What I judged needs no
decision I said in the report, with why.
