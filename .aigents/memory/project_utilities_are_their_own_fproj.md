---
name: utilities-are-their-own-fproj
description: "Since 2026-12-05 Compze's utilities (Contracts, Unit, Underscore, xUnit trio, Must, Threading family) live in mlidbom/Compze.Utilities at C:\\Dev\\Compze.Utilities, released per family by tag through compze-owner-rep; Compze and DbPool stay on Threading 0.17/0.18/0.9.2 until they move together"
metadata:
  node_type: memory
  type: project
  originSessionId: 15e9af9d-d332-4dad-9f46-f1488232846b
  modified: 2026-12-05T21:35:00.073Z
---

The ten utility packages moved out of Compze on 2026-12-05 (Magnus's go, topic 5fcc183f7e254f758985e508e6e7a36a). They
are in mlidbom/Compze.Utilities, checked out at `C:\Dev\Compze.Utilities`, in six release families with a version each.
`ReleaseFamilies.props` there gives every family's version, and no project file has one. A release is the tag
`<family>/v<version>`, such as `Compze.Threading/v0.19.0-alpha`, on compze-owner-rep's go. Its `dev_docs/moving-in-from-compze.md`
is the as-built record.

**Why:** a utility release no longer drags Compze's packages through Compze's whole verification; Magnus decided the
families keep their own cadence ("I don't think their release cadence needs to be synced").

**How to apply:**
- **Change a utility in Compze.Utilities,** never in Compze: Compze takes them as packages, at the versions in its
  `CompzePackagesFromOtherRepositories.props`. Compze.Internals.SystemCE stays in Compze; the utilities keep copies of the
  few helpers they used.
- **Compze's `src/` stays on the Contracts, Unit and Underscore versions its packages were released with;** its other
  projects take the newest.
- **The Threading family is the exception:** every Compze project, tests included, stays on Threading 0.17.0-alpha,
  Interprocess 0.18.0-alpha and Testing 0.9.2-alpha. So does DbPool's `src/`. Interprocess requires exactly its own
  family's Threading and reaches the tests through Compze.Hosting, Tessaging and DbPool. A newer family in the tests alone
  fails restore (NU1608 or NU1605). Compze and DbPool move to it together, each as a release (compze-owner-rep, 2026-12-05).
- **Moving projects between repositories:** Compze's `C-Export-ProjectsWithHistory` and `C-Replace-ProjectsWithPackages`.
  Verify that a switch releases nothing by packing both sides and comparing the nuspecs' dependencies.

Related: [[dbpool-moves-to-its-own-fproj]], [[compze-owner-rep-owns-dbpool-after-the-move]], [[route-what-needs-magnus-through-compze-owner-rep]].
