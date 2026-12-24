---
name: utilities-are-their-own-fproj
description: "Compze's utilities (Contracts, Unit, Underscore, SystemBX, Must, the xUnit trio) live in mlidbom/Compze.Utilities since 2026-12-05, owned by utilities-head since 2026-12-19; the Threading packages in mlidbom/Compze.Threading, owned by threading-head, since 2026-12-19; Compze takes them as packages at the versions in CompzePackagesFromOtherRepositories.props"
metadata:
  node_type: memory
  type: project
  originSessionId: 15e9af9d-d332-4dad-9f46-f1488232846b
  modified: 2026-12-19T08:30:00.000Z
---

The utility packages moved out of Compze on 2026-12-05 (Magnus's go, topic 5fcc183f7e254f758985e508e6e7a36a), into
mlidbom/Compze.Utilities. Each release family has its own version and tag, such as `Compze.Threading/v0.31.0`. Since
2026-12-19 their owner is the raigent **utilities-head** (aigent:480e78cd0b1980db811dd6a21d9fa787): their releases,
their decisions, and what goes into them. The same day the Threading packages (Compze.Threading with its analyzers,
Threading.Interprocess, Threading.Testing) moved on into mlidbom/Compze.Threading, an fproj of its own whose head is
**threading-head** (aigent:ffd86bb903f984bbbbd1b6639334b1d2).

**Why:** a utility release no longer drags Compze's packages through Compze's whole verification; Magnus decided the
families keep their own cadence ("I don't think their release cadence needs to be synced").

**How to apply, from Compze's side:**
- **Never change a utility in Compze.** A bug or a wish goes to utilities-head, or for Threading to threading-head,
  as a consumer's wish, weighed by [[compze-threading-pit-of-success]] for Threading. Compze.Internals.SystemBX, Compze's kitchen sink, is infra-head's since 2026-12-24.
- **Compze takes them as packages,** at the versions in `CompzePackagesFromOtherRepositories.props`. On 2026-12-19:
  Threading 0.30.0, Interprocess 0.30.0-alpha (it requires exactly its own Threading version), Threading.Testing
  0.29.0-alpha. Moving Compze onto a newer family is a Compze release.
- **A breaking release** of theirs is published only with Compze ready to release on it right after, and the
  consumers' owners told to hold in between: the head tells compze-owner-rep first.
- **Moving projects between repositories:** Compze's `C-Export-ProjectsWithHistory` and `C-Replace-ProjectsWithPackages`.

Related: [[dbpool-moves-to-its-own-fproj]].
