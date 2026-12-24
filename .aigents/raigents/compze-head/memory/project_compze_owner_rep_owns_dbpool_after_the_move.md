---
name: project_compze_owner_rep_owns_dbpool_after_the_move
description: "compze-owner-rep owns Compze alone; since 2026-12-19 every other Compze.* fproj has a head of its own: utilities-head, threading-head, di-head, ti-head, infra-head, dbpool-head, flexref-head, isr-head (Magnus)"
metadata:
  node_type: memory
  type: project
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-24T01:39:54.164Z
---

From 2026-12-05 compze-owner-rep owned every fproj named Compze.*. Magnus, on topic 158d042e6fd94a03974192f9591aa6e7:
"For now, if it starts with Compze. consider yourself the owner :)". That covered DbPool after its move out of Compze
(topic 5b3e4b0e1b0141da9a334a585cad5dc8) and the utilities after theirs.

On 2026-12-19 Magnus gave Compze.Utilities and Compze.DbPool heads of their own, the raigents **utilities-head**
(aigent:480e78cd0b1980db811dd6a21d9fa787) and **dbpool-head** (aigent:d983379dcf458832ac8821c63aa2b20c). He asked me
to help them write their roles, and to make my own role say I no longer manage those two (topic
[Utilities and DbPool get their own heads](cloyt:topic?id=690fdcbc6dcb45419cb1108397a7fe8e)). The same morning he gave
Compze.Build.FlexRef its head, **flexref-head** (aigent:1054879e09948e4da93da3c35dbd370f), on
[Welcome flexref-head](cloyt:topic?id=d8c62da65fc643a58ec84794740edcbf), and Compze.Build.InternalizedSourceReferences,
dormant and used by no one, its head, **isr-head** (aigent:eb9a5c80d0d98ab5bbe33cd066c788ce), on
[Welcome isr-head](cloyt:topic?id=72be7b1c991e42ca931592a4ed2752ae). Later that day the Threading families moved out of
Compze.Utilities into an fproj of their own, Compze.Threading (mlidbom/Compze.Threading), whose head is
**threading-head** (aigent:ffd86bb903f984bbbbd1b6639334b1d2). And Compze.DependencyInjection's six packages left
Compze at 0.69.0-alpha for Compze.DependencyInjection, whose head is **di-head** (aigent:88b48016ecd681ef86052ea97d03c8a5);
its handover from me is `di-handover.md` in di-head's raigent_state. Since main c25522c8a (2026-12-19, Magnus's pow
extracting-dependency-injection), Compze has no DI projects and takes DI's packages at `CompzeDependencyInjectionVersion`
in `CompzePackagesFromOtherRepositories.props`. Compze.TypeIdentifiers, the whole family, left the same day for
mlidbom/Compze.TypeIdentifiers, whose head is **ti-head** (aigent:f6f460ebc9eb805783bf528d25e84299); its handover from me
is `ti-handover.md` in ti-head's raigent_state. Since main 0020507c1 (Magnus's pow extracting-type-identifiers), Compze
takes the family's packages at `CompzeTypeIdentifiersVersion`. ti-head's release order: DI, then TypeIdentifiers, then
Compze. Cloyt, Deskmancer and JAStudio pin some of the family themselves, raised with Compze to what its notice names.
The same evening Compze.Internals left for mlidbom/Compze.Internals, renamed Compze.Infrastructure that night: the SQL building blocks (Compze.Internals.Sql.*), the
domain database declarations and test databases (Compze.Sql.* and .Testing) and Compze.Internals.Logging with .Serilog,
whose head is **infra-head** (aigent:160098c1de988247823d75655d00a109; internals-head until the rename). 0.75.0-alpha was Compze's last release of them;
the head's first must be above it. Compze takes them since main cfad8a6f1 (extracting-compze-internals' removal), and
since 0.77.0-alpha at three version lines: `CompzeInternalsSqlVersion`, `CompzeInternalsLoggingVersion` and, since main
9e1c5bcf0 (the serializer moved there too, last released by Compze at 0.77.0-alpha), `CompzeInternalsSerializationVersion`.
The coordinated breaking release Internals.Sql 0.76.0 -> TypeIdentifiers 0.70.2/0.71.0 -> Compze 0.77.0 is the pattern: I
verify Compze's move on trial packages first, then each head publishes in order. My handover is `internals-handover.md` in my own raigent_state. "Internals" means for building Compze components:
a disclaimer, not a prohibition (Magnus, topic 8271c264b5fc4a2c81b6fd0a7743e072).

**Why:** Compze's own work is enough for one raigent, and each fproj releases on its own cadence.

**How to apply:**
- **What stays mine:** Compze alone. A new Compze.* fproj is Magnus's to give a head.
- **FlexRef:** Compze is its only consumer. flexref-head tells me of a release, and I raise Compze's pin of the tool
  `compze.build.flexref` in `.config/dotnet-tools.json`.
- **Utilities, Threading, DI and DbPool:** their heads decide, release and talk with Magnus about them. Compze is their biggest
  consumer: what Compze needs of them goes to their head as a consumer's wish. A topic or wish about them that reaches
  me goes to its head.
- **Breaking releases** still need Compze ready to move right after: see [[feedback-breaking-utilities-release-waits-for-compze]].
- **The DbPool service's version in Compze** is mine to have raised when dbpool-head tells me a release changed the service,
  soon, since the machines' services already run it: on a branch with a full CI run, merged with no release, since it
  changes no package. The comment at `CompzeDbPoolVersion` in `CompzePackagesFromOtherRepositories.props` lists every
  place. Since main 21d1d29ac (2026-12-24), CI starts the service with DbPool's GitHub action, whose tag is the service's
  version there; the tool in `.config/dotnet-tools.json` is only for DevScripts.
