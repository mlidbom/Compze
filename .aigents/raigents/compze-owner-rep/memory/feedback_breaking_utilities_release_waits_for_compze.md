---
name: feedback-breaking-utilities-release-waits-for-compze
description: A breaking Compze.Utilities or DbPool release is published only together with Compze moving onto it; else consumers who raise every Compze line get packages that fail at runtime
metadata:
  node_type: memory
  type: feedback
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-14T16:09:56.902Z
---

A breaking release of Compze.Utilities or Compze.DbPool, such as a namespace or type rename, publishes only when Compze
and DbPool are ready to release on it right after. NuGet's ranges (`>= 0.7.0`) accept the next 0.x minor, so a consumer
that raises every Compze line, as the upgrading-compze-packages skill says, gets Compze binaries built on the old
version beside the new one: they fail at runtime.

**Why:** 2026-12-14, the BX rename. I gave the go for Utilities' eight families (Unit 0.8.0 moved Unit to the namespace
`Compze`, SystemCE became SystemBX) while Compze's wave was planned for later. Deskmancer's and JAStudio's 0.56.1
upgrades were under way at the time. Luckily neither raised a Utilities line. I told the three owners to hold, and
added a hold to the skill until Compze and DbPool release.

**How to apply:** for a breaking Utilities or DbPool release, prepare Compze's and DbPool's moves first. Then tag
Utilities, and release DbPool and Compze right after. Or, if a window can't be avoided, tell the owners to hold before
the tags, and put the hold in the upgrade skill. Since 2026-12-19 the tags are utilities-head's and dbpool-head's: they
tell me before a breaking tag, and I prepare Compze's move and release it right after. See
[[project_compze_owner_rep_owns_dbpool_after_the_move]].

**Also learned that day:** I committed this memory on the main checkout's main during another haigent's freeze, meaning
to push it later. The haigent fast-forwards main in that same checkout: its fast-forward was refused, and its chained
push sent my commit instead. During a freeze, commit memory on a branch of its own, or not at all, until the push.
