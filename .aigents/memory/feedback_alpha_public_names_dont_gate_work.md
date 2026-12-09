---
name: feedback-alpha-public-names-dont-gate-work
description: "Public names of Compze's alpha packages don't wait for Magnus's decision: choose them well, mark them review-naming:, and go on; show them in the report"
metadata:
  node_type: memory
  type: feedback
  originSessionId: 17041f84-2cd6-4beb-91b0-43e753208cae
  modified: 2026-11-24T17:28:45.663Z
---

Public API names in Compze's alpha packages don't gate the work or its release on Magnus's decision. The agent chooses
them by the naming standards, marks each with a `review-naming:` comment at the code, and goes on; the report shows them,
each explained, for him to object to if he wants.

**Why:** Magnus, 2026-11-24, asked to approve the public names of the memory image state store kept in tables (new
packages at 0.1.0-alpha): "You know what. I'm embracing our alpha status. We are moving too fast for me to be able to
decide if this is good or not. Go with it :)"

**How to apply:** for a package whose version is alpha, don't put public names to him as a question that holds a merge or
a release; list them in the report instead. Which names to show at all: [[feedback-name-reviews-are-for-public-api-only]].
A package past alpha, or a rename of an existing public name that consumers use, is still his to decide.
