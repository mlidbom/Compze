---
name: a-new-compze-threading-waits-for-tessaging
description: Compze can't take a new Compze.Threading until Compze.Infrastructure and Compze.Tessaging have released on it, because Compze.Threading.Interprocess requires one exact Threading version; the release order of the fprojs, and how to check a raise before planning it
metadata:
  type: project
  originSessionId: aa3d6b82-ba76-4e7b-a6d2-43be4369b73d
  modified: 2026-12-24T18:25:25.189Z
---

Each version of Compze.Threading.Interprocess requires exactly one version of Compze.Threading. Compze.Tessaging,
Compze.Hosting and Compze.Internals.Testing bring Interprocess in. So a Compze that raises Compze.Threading before they
have released on it gets NU1608 [Detected package version outside of dependency constraint] in the projects that use them,
in Compze.DocumentDb and Compze.Teventive.TeventStore.Typermedia too, whose consumers would get it as well. A warning
fails `C-Verify-ReleaseCommit`.

The order that worked on 2026-12-24, for Compze.Threading 0.33.0: Compze.Threading, then Compze.Must and
Compze.DependencyInjection, Compze.TypeIdentifiers, Compze.Infrastructure, Compze.Tessaging, and Compze last (0.118.0-alpha).

**Why:** the plan to raise ten packages at once left out what the unraised ones require, and Compze's release then waited
for two more releases, Compze.Infrastructure's and Compze.Tessaging's. compze-head decided against referencing
Interprocess directly to get around it: it would give packages a dependency they don't use, and not help every consumer.

**How to apply:** before planning such a raise, set the versions, run `dotnet restore Compze.AllProjects.slnx`, and look for
NU1608. The packages it names in each `project.assets.json` are the ones that must release first. A mix also shows as an
old version still resolved: Compze.Tessaging must take the new Compze.TypeIdentifiers and Compze.Infrastructure packages
as well, not only Compze.Threading.

Related: [[utilities-are-their-own-fproj]], [[project-nugets-cached-feed-index-hides-a-just-served-version]].
