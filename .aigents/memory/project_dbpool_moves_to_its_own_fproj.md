---
name: dbpool-moves-to-its-own-fproj
description: "DbPool is its own fproj since 2026-12-05: mlidbom/Compze.DbPool at C:\Dev\Compze.DbPool, released by tag through compze-owner-rep; steps 1-7 released (0.16.0-alpha); 0.17.0-alpha serves protocol version 2 alone"
metadata:
  node_type: memory
  type: project
  originSessionId: 41a779ab-8ac3-47ac-ad9f-9f3daec7c9bc
  modified: 2026-12-05T12:15:02.742Z
---

DbPool moved out of Compze on 2026-12-05 (Magnus's go, topic 5b3e4b0e1b0141da9a334a585cad5dc8; plan and as-built in
`src/Compze.DbPool/dev_docs/TODO/becoming-its-own-fproj.md` of the new repository). Steps 1-7 are released: the family at
0.16.0-alpha, Compze on it since its release of 2026-12-05 16:14Z. 0.15.0-alpha was rolled back the same day for two bugs
in ending lock-holding sessions, fixed in 0.15.1-alpha.

0.17.0-alpha (2026-12-05 16:53Z) serves protocol version 2 alone, so a client of 0.15.1-alpha or earlier is refused; both
machines' services run it. Compze's pin of the service tool stays at 0.16.0-alpha until some later Compze release raises
it (compze-owner-rep agreed): its 0.16 client and that service speak version 2.

**Why:** DbPool's coupling to Compze made it release with Compze and run in Compze's CI; Magnus: decoupling the release
processes is something he "will frigging love".

**How to apply:**
- **Work on DbPool in C:\Dev\Compze.DbPool,** in a worktree under `C:\Dev\Compze.DbPool.worktrees`, never in Compze: Compze
  has no DbPool code left. Its own Claude rules are in `.claude/rules/02-dbpool`.
- **A release:** raise `Version` in `Directory.Build.props` (one version for all seven packages), a section in the root
  `CHANGELOG.md`, CI green on the commit (dispatch `ci.yml` on a branch: pushes to main start it, branches don't), then
  compze-owner-rep's go, fast-forward main, push the tag `v<version>`. `publish.yml` checks for the passed CI run.
- **After a release that changes the service:** update both machines' services (standing approval) with the moved
  `C-Update-InstalledDbPoolService` (`DevScripts/Compze.DbPool.psm1`), and raise Compze's pin in
  `.config/dotnet-tools.json` through a Compze release, through compze-owner-rep.
- **Compze references DbPool's packages at explicit versions,** not flex references: FlexRef's sync breaks a flex reference
  whose project has left the repository.
- **A breaking change to Compze.Threading or Compze.Threading.Interprocess keeps the old API through one release,** since
  Compze's tests run DbPool's released packages against Compze's own.
- **A service of a pool of its own** (`C-Start-DbPoolService -PoolName`, for measurements) leaves its databases on the
  servers: drop them with `C-Stop-DbPoolService -DropItsDatabases` or `C-Remove-DbPoolDatabases -PoolName`.
- **Putting a service back to an earlier version** works with `C-Update-InstalledDbPoolService` since 0.15.1-alpha.
- compze-owner-rep owns the fproj for now (Magnus, 2026-12-05).

Related: [[route-what-needs-magnus-through-compze-owner-rep]], [[standing-approvals-dbpool-service-and-superseded-ci-runs]], [[compze-owner-rep-owns-dbpool-after-the-move]].
