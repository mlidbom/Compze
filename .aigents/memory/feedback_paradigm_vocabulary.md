---
name: paradigm-is-vision-level-vocabulary-only
description: "In Compze, 'paradigm' is reserved for the vision level (the T = paradigm shift); never use it as the genus noun for Tessaging/Typermedia in hosting code or docs — say 'feature'/'capability' inside hosting, 'communication style' when describing what they are, or just name them."
metadata: 
  node_type: memory
  type: feedback
  originSessionId: 61d7f98e-e43e-4cc7-9c61-26d2f564a7ed
---

Magnus rejected my use of "paradigm" as the collective noun for Tessaging/Typermedia in hosting code and
documentation ("a paradigm's pipeline reads rather strange"). The agreed vocabulary (commit 04c1f360d):
**vision level** (website, framework intro) keeps "paradigm"; **describing Tessaging/Typermedia themselves**
uses "communication style" or just their names; **inside hosting code/docs** only "feature"/"capability" or the
concrete names — phrases like "paradigm-blind" become "knows nothing of Tessaging, Typermedia, or any other
capability".

**Why:** a paradigm is a way of thinking; it doesn't have a pipeline or an address — its implementation does.
And the hosting design's whole point is that hosting has no concept of what kind of thing plugs in; naming the
genus inside hosting vocabulary hands hosting a concept the design forbids.

**How to apply:** when writing any Compze doc or XML summary about hosting, never reach for "paradigm" as the
genus. In Compze this concerns the website's pages about Tessaging and Typermedia, in `src/Websites/Website/docs`: hosting
itself is in Compze.Tessaging, see [[tessaging-is-its-own-fproj]].
