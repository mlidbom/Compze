---
name: dbpool-moves-to-its-own-fproj
description: "DbPool is its own fproj since 2026-12-05, mlidbom/Compze.DbPool, owned by dbpool-head since 2026-12-19; how Compze consumes it: explicit package versions, the service tool's pin, wishes to dbpool-head"
metadata:
  node_type: memory
  type: project
  originSessionId: 41a779ab-8ac3-47ac-ad9f-9f3daec7c9bc
  modified: 2026-12-19T08:30:00.000Z
---

DbPool moved out of Compze on 2026-12-05 (Magnus's go, topic 5b3e4b0e1b0141da9a334a585cad5dc8), into
mlidbom/Compze.DbPool. Since 2026-12-19 its owner is the raigent **dbpool-head**
(aigent:d983379dcf458832ac8821c63aa2b20c): its releases, its decisions, its service on Magnus's machines, and the
memories about it, in DbPool's own `.aigents/memory`.

**Why:** DbPool's coupling to Compze made it release with Compze and run in Compze's CI; Magnus: decoupling the release
processes is something he "will frigging love".

**How to apply, from Compze's side:**
- **Work on DbPool belongs to dbpool-head.** A bug or a wish found from Compze goes to it as a consumer's wish, with a
  `todo:compze:`-style comment at Compze's workaround. Never change DbPool from Compze.
- **Compze takes DbPool's packages at one explicit version,** `CompzeDbPoolVersion` in
  `CompzePackagesFromOtherRepositories.props`, not as flex references: FlexRef's sync breaks a flex reference whose
  project has left the repository.
- **Compze's CI starts the service with DbPool's GitHub action** `start-dbpool-service` since 2026-12-24, at the tag that
  `build-and-test/action.yml` and `flake-hunt.yml` name: the tag is the service's version. A fix to how CI starts the
  service, or its servers on Windows, is made in the action, by dbpool-head.
- **Compze pins the service tool** `compze-dbpool-service` in `.config/dotnet-tools.json` for DevScripts'
  `C-Measure-DatabaseServerConnections`. The comment at `CompzeDbPoolVersion` lists everything raised together.
- **The test-database adapters stay in Compze.**

Related: [[standing-approvals-dbpool-service-and-superseded-ci-runs]], [[project_test_database_servers_on_threadripper]],
[[utilities-are-their-own-fproj]].
