---
name: project-release-wave-preparation
description: "What preparing a Compze release still needs beyond the skill: since 2026-12-18 every release publishes all packages at one version; renamed packages' changelogs, and local builds under final versions"
metadata:
  node_type: memory
  type: project
  modified: 2026-12-18T16:00:00.000Z
---

**Since 2026-12-18 every Compze release publishes all of its packages at one version** (`CompzeVersion.props`), and
each change's changelog entry is a file of its own, `src/<PackageId>/changelog-entries/<name>.md`, which
`C-Prepare-Release` moves into the new version's section. The skill
`releasing-compze-packages` holds the procedure and Magnus's bump rule. Before that, each package had its own version,
entries went into the top section, the released version's, and preparing split it; a package left behind could break a
consumer. None of that applies any more, nor the lockstep releases of Compze.Internals.Logging and its Serilog backend.

What the skill doesn't say:

- **Renamed packages** (`Compze.Internals.Sql.*` → `Compze.Sql.*`, `Compze.Internals.Serialization.Newtonsoft` →
  `Compze.Serialization.Newtonsoft`, `Compze.Internals.Transport.AspNet` → `Compze.Tessaging.Transport.AspNetCore`)
  need an entry naming the old package, and the changelog header's "All notable changes to X" must be updated: the old
  name lingers there otherwise.
- **Local builds under final versions stay out of the consumers' cache since 2026-12-12:** Compze's checkouts restore
  into a packages folder of their own, `~/.nuget/compze-packages` (`RestorePackagesPath` in `Directory.Build.props`;
  `NUGET_PACKAGES` still wins), so a package that `C-SimulateRelease` or `C-Pack -CI` packs under a release number never
  reaches the folder consumers restore from. `C-Clear-NuGetCache` clears Compze's folder.
