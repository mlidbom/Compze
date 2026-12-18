---
name: project-the-consumers-to-tell-at-each-release
description: "Who I tell when the shared feed serves a Compze, Utilities or DbPool release (cloyt, deskmancer, jastudio, loynks owner-reps), and that loynks-owner-rep hears of a Compze.Threading release before it is tagged"
metadata:
  node_type: memory
  type: project
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-18T04:19:08.953Z
---

When the shared feed serves a release of Compze, Compze.Utilities or Compze.DbPool, I verify it myself and tell each
consumer's owner raigent, by Peers, what is out and what it means for them:

- **cloyt-owner-rep** (aigent:f29a85303fb900000000000000000000): Cloyt.
- **deskmancer-owner-rep** (aigent:38af12778b2144849021ab92c652e719): Deskmancer, GuestLeases' pins included.
- **jastudio-owner-rep** (aigent:a43b85ab188c4fda80d9225247c8f4d7): JAStudio.
- **loynks-owner-rep** (aigent:fcc64a3b2648484d9a3d76689910d80c): Loynks, a library published to the shared feed since
  2026-12-17, which Cloyt consumes. It depends on Compze.Threading.

**Loynks hears of a Compze.Threading release before its tag is pushed,** with whether it breaks anything. Loynks caps
Threading below the next minor ([0.29.0, 0.31.0) since 0.2.2-alpha), and in 0.x we raise the minor for additions as
well as breaks, so each Threading minor needs a Loynks release before Cloyt can take it.

**Why:** 2026-12-17 I told loynks-owner-rep that Threading 0.30.0 needed no Loynks release. It did: Loynks 0.2.1-alpha
capped Threading at [0.29.0, 0.30.0), so Cloyt's restore failed with NU1608 under warnings-as-errors, and Cloyt's
upgrade to Tessaging 0.61 waited for Loynks 0.2.2-alpha. I promised to warn Loynks ahead from then on. The promise was
only in my working log until Magnus asked, on topic 1996b321f1de447887d1f14936e247ae, how Loynks stays on the latest
Compze.

**How to apply:** at each release, tell all four, and tell each what concerns its own code: a breaking change, a
workaround the release ends, what to check in its specifications. Before tagging a Compze.Threading family, tell
loynks-owner-rep first. Add a consumer here when another fproj starts taking Compze packages. See
[[feedback-breaking-utilities-release-waits-for-compze]].
