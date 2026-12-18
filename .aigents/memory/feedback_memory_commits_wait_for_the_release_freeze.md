---
name: feedback-memory-commits-wait-for-the-release-freeze
description: "Never commit to main while another haigent holds Compze's release freeze, memories included: commit them on your branch, which brings them to main with its merge"
metadata:
  type: feedback
---

The user-level rule says to commit a memory on main in the main checkout and push. In Compze, not while another haigent
holds the release freeze: a commit on main moves main under that haigent's verified commit, and it has to merge main and
verify its release again. On 2026-12-18 a memory commit, b0b7c6478, did that to at-rest-ends-at-the-hosts-edge.

**Why:** compze-owner-rep releases one at a time, and the freeze holds main still while the haigent holding it verifies
its exact commit in CI and fast-forwards main to it.

**How to apply:** a haigent commits its memory changes on its own branch, which brings them to main with its merge; on
main only while it holds the freeze itself. Ask compze-owner-rep when unsure who holds it.

Related: [[feedback_route_what_needs_magnus_through_compze_owner_rep]]
