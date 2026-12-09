---
name: feedback-tcp-protocol-aigent-is-tcp-only
description: "The aigent on the branch tcp-protocol answers for the TCP transport and what belongs to it; what its work turns up outside that goes to compze-owner-rep, which opens the topic (Magnus 2026-12-02)."
metadata:
  node_type: memory
  type: feedback
  originSessionId: ec8451f0-ae6d-4751-9d66-499eb7898788
  modified: 2026-12-02T21:50:03.303Z
---

The aigent that works on the branch `tcp-protocol` is responsible for the TCP transport, the registry across machines
and the across-machines lab. What its work turns up outside that is not its to put to Magnus or to fix: it sends
compze-owner-rep what it found, with Magnus's words when he said so, and compze-owner-rep opens a topic of its own or
starts a piece of work. The tcp-protocol aigent then closes its own topic with a pointer.

Magnus, 2026-12-02, twice the same evening:

- On a topic about HTTP's missing connect timeout and keepalive: "Not your responsibility. You are TCP. Have owner-rep
  create a topic for this."
- On a topic about threadripper's Hyper-V switch and firewall rule: "This does not sound like your responsibility.
  Please ask compze-owner-rep to start up a pos that does this on both this machine and threadripper and to create a
  topic with the details there. Then we close this".

**Why:** his words, above. My reading: one aigent, one subject, and the head of Compze (compze-owner-rep) decides who
takes what falls outside it.

**How to apply:** before opening a topic for something found, ask whether it is TCP's. If not, send it to
compze-owner-rep in one complete message and say in the report that it went there. A design question on main's
multiplexed transport goes to compze-owner-rep as well: the transport is its, even where the TCP transport runs on it.
See [[feedback_open_questions_get_topics_of_their_own]].
