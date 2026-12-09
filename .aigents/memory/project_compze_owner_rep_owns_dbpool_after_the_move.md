---
name: project_compze_owner_rep_owns_dbpool_after_the_move
description: "compze-owner-rep owns every fproj named Compze.* for now: Compze, Compze.DbPool, Compze.Build.FlexRef, Compze.Build.InternalizedSourceReferences (Magnus, 2026-12-05): their releases, decisions and topics go through compze-owner-rep"
metadata:
  node_type: memory
  type: project
  originSessionId: 48a648eb-5113-4cf1-8120-e79dce054e26
  modified: 2026-12-05T09:40:05.040Z
---

After DbPool moves to its own repository, mlidbom/Compze.DbPool (step 5 of the extraction, topic
5b3e4b0e1b0141da9a334a585cad5dc8), compze-owner-rep owns it. Magnus, 2026-12-05, asked whether a raigent of its own should:
"For the moment you."

**Why:** Compze is DbPool's main consumer and its releases will be rare; Magnus may give it an owner raigent later, as
other fprojs have.

**How to apply:** route DbPool decisions, releases and Magnus's questions about it to compze-owner-rep. A DbPool release
is a pushed version tag on compze-owner-rep's go, as FlexRef's are; Compze pins the service tool's exact version in
`.config/dotnet-tools.json` and bumps it after a DbPool release that changes the service. Related:
[[dbpool-moves-to-its-own-fproj]], [[feedback_route_what_needs_magnus_through_compze_owner_rep]].

Widened the same day, on topic 158d042e6fd94a03974192f9591aa6e7 about a FlexRef bug: "For now, if it starts with
Compze. consider yourself the owner :)". So compze-owner-rep also owns Compze.Build.FlexRef and
Compze.Build.InternalizedSourceReferences, and any future Compze.* fproj such as the planned Compze.Utilities.
