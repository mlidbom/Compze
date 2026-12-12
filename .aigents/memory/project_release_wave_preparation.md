---
name: project-release-wave-preparation
description: "How a Compze release wave is prepared — the top changelog section is the working section, so prep means splitting it and restoring the released one"
metadata: 
  node_type: memory
  type: project
  originSessionId: ab8a054c-00fe-4ada-955a-73044c8aecce
  modified: 2026-12-09T00:01:04.351Z
---

Compze release prep (validated with `C-SimulateRelease`, which packs with real versions and dry-runs
`.github/scripts/Publish-NuGetWithReleases.ps1`): a package is detected as new purely by the absence of a
`{PackageName}/v{Version}` git tag, and publishing aborts unless its `CHANGELOG.md` has a `## {Version}`
section with content. Since 2026-11-12 the section must also hold the exact generated line stating the Compze dependency
floors the version raises across a minor version over the previous published version (the release prints the line to add);
a wave's first release of a package after a minor release of its dependency almost always needs one.

**Since 2026-11-14 `C-Prepare-Release` (DevScripts) does the split, the version bumps and the dependency floors
lines,** for every package whose top section gained lines since its release tag: minor bumps by default, `-Patch` and
`-PackageId` to choose. The bump level is still the judgment below: run it once per level with the packages for that
level. The first wave it prepared was .NET 11's, 65 packages. What follows is what it automates.

**The non-obvious part:** during a development cycle new changelog bullets are written into the changelog's
**top section — which is the previously released version's heading**, not an "Unreleased" one. So preparing a
wave is not "add a section", it is a *split*: everything the top section gained since the last release tag
moves under the new version heading, and the released section is restored to the text it actually shipped
with (`git show <last-release-commit>:src/<pkg>/CHANGELOG.md`). Bullets that were *edited in place* count as
new content — the edited text describes post-release behavior, so it belongs to the new version while the
released section keeps its original wording.

**Bump level — Magnus's rule (he corrected me on this 2026-07-23):** patch for anything **without significant
changes**, minor only for changes a consumer actually meets. "Breaking" is *not* the trigger: narrowing a
member nobody outside the type could call (`public override` → `protected override` on the DI adapters'
`CreateCloneContainerBuilder`) is a patch, and so is the whole `_internal`/`_private` namespace sweep, which
touches almost every package but changes no public surface. The oracle that decides it: diff the set of
namespace-qualified public/protected declarations between the release tag and HEAD — a package whose set is
unchanged is a patch. His reasoning: minor bumps must keep *meaning* something, otherwise the wave inflates
every package at once. (0.10 after 0.9 is not the problem — semver and NuGet compare components numerically,
so 0.10.0 > 0.9.0 resolves fine; only naive string sorting looks wrong.)

**Trap when merging main after main released the same package** (2026-12-09): git auto-merges the changelog cleanly,
but main's release opened a new top section above yours, so your bullets end up under the section main just released.
After such a merge, move them up to the new top section, or `C-Get-PackagesChangedSinceTheirRelease` and the preparation
treat them as already shipped.

Packages whose only diff is an unused-using removal are deliberately not released. **Nothing checks such partial releases since
2026-12-12** (the post-release binding check was deleted on Magnus's word: "We are alpha. Things break. When they break
we fix them."): when a consumer hits a missing type or member at runtime, release the dependent package then. Renamed packages
(`Compze.Internals.Sql.*` → `Compze.Sql.*`, `Compze.Internals.Serialization.Newtonsoft` →
`Compze.Serialization.Newtonsoft`, `Compze.Internals.Transport.AspNet` →
`Compze.Tessaging.Transport.AspNetCore`) need a rename bullet naming the old package, and the changelog
header's "All notable changes to X" must be updated — the old name lingers there otherwise.

**Local builds under final versions stay out of the consumers' cache since 2026-12-12:** Compze's checkouts restore
into a packages folder of their own, `~/.nuget/compze-packages` (`RestorePackagesPath` in `Directory.Build.props`;
`NUGET_PACKAGES` still wins), so a package that `C-SimulateRelease` or `C-Pack -CI` packs under a release number never
reaches the folder consumers restore from. `C-Clear-NuGetCache` clears Compze's folder. The cleaner
(`C-Clear-ReleasedLocalBuilds`), the pending-release feed and the trial builds are gone: a consumer gets a version from
the shared feed once it is released.

Related: [[project_logging_serilog_lockstep_versioning]] (a lockstep pair must be bumped together even when
one has no changes of its own).
