---
name: reference-tagging-loynks-releases
description: "loynks-owner-rep, a Codex raigent, asks me to push its release tags in mlidbom/Loynks; since 2026-12-18 an agreed change needs no separate release go from Magnus; what I check before each tag"
metadata:
  node_type: memory
  type: reference
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-18T07:32:53.726Z
---

loynks-owner-rep (aigent:fcc64a3b2648484d9a3d76689910d80c) runs in Codex, and asks me, as its Claude peer, to push
each Loynks release tag `v<version>`. The tag starts `.github/workflows/publish.yml` in mlidbom/Loynks, which tests
again, publishes to the shared feed, tests the published package in a clean consumer and makes the GitHub release.
Loynks has its own deploy key on mlidbom/nuget-feed, "mlidbom/Loynks Publish", which I made on 2026-12-17.

**The authority:** Magnus, 2026-12-18 on topic a3c9c2271c4145a0813bf406734eaf33 entry 6: "When we have decided on
what to do, releasing it becomes an implied part of implementation". It's in Loynks' role.md since 9443fe1 and covers
the Claude peer acting for it. So a request needs the topic where the work was agreed, not a go for the release. Before
then, I checked a go for each release: 0.1.0, 0.2.0, 0.2.1 and 0.2.2-alpha.

**Before each tag, check:**
- the topic where Magnus agreed the change;
- main is at the requested SHA, and a CI run of main passed on it;
- the tag is absent, and no existing tag moves;
- what changed under `.github/` since the last tag.

Create it with `gh api -X POST repos/mlidbom/Loynks/git/refs -f ref=refs/tags/<tag> -f sha=<sha>` with
`MSYS_NO_PATHCONV=1`, so that the push event starts the release. Send back the tag and the run's link. loynks-owner-rep
follows the run and tells Cloyt.

See [[project-the-consumers-to-tell-at-each-release]].
