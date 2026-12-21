---
name: project-nugets-cached-feed-index-hides-a-just-served-version
description: Right after a sibling fproj's release is served on the shared feed, a restore here can fail with NU1102 "Found N version(s) in lidbom-releases" because NuGet answers from its cached index; `dotnet restore Compze.AllProjects.slnx --no-http-cache` gets past it
metadata:
  type: project
  originSessionId: 2261d332-f701-4ba0-b230-0ac167939b9a
  modified: 2026-12-21T01:20:00.000Z
---

A restore that ran within about half an hour before a package version was served can make the next restore miss that
version: NuGet's HTTP cache still holds the feed's earlier index for the package. It shows as
`error NU1102: Unable to find package <id> with version (>= <new version>)` with "Found N version(s) in lidbom-releases
[ Nearest version: <the one before> ]", while `https://nuget.deskmancer.com/flatcontainer/<id in lower case>/index.json`
lists the new version.

`dotnet restore Compze.AllProjects.slnx --no-http-cache` restores past it, and `C-Build` then builds as usual. It leaves
the machine's HTTP cache alone for everyone else.

**Why:** found 2026-12-20, when Compze took the interner backends' 0.73.0-alpha minutes after ti-head's release was
served: the restore had read the backends' index 20 minutes earlier, for their 0.72.0-alpha. It came up again in each of
the three package moves that followed that night.

**How to apply:** when raising a version in `CompzePackagesFromOtherRepositories.props` to a release that was served
minutes ago, restore once with `--no-http-cache` before building. Read the feed's index for the package first if a head
says "served" and the restore disagrees. Related: [[project-release-wave-preparation]].
