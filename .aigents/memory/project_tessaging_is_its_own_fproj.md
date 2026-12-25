---
name: tessaging-is-its-own-fproj
description: "Tessaging is its own fproj since 2026-12-24, mlidbom/Compze.Tessaging, with Compze.Hosting; Compze takes its packages at CompzeTessagingVersion; its pages on compze.net are its own since 2026-12-25; wishes go to tessaging-head"
metadata:
  type: project
---

Compze.Tessaging with its family, Compze.Hosting and Compze.Hosting.Testing left Compze on 2026-12-24, exported from main at `230d819620`
(0.116.0-alpha, Compze's last release of them) into [mlidbom/Compze.Tessaging](https://github.com/mlidbom/Compze.Tessaging), checked out at
`C:\Dev\Compze.Tessaging`. The plan was in nine steps on
[Extracting tessaging](cloyt:topic?id=7460b0b312ad4fef88b19041e0c8307b).

**Why:** Magnus: "the part that is a clean separate thing that could be extracted is Tessaging". All couplings to the stores were cut first: Tessaging
knows no taggregate and no store, and a policy there must go on guarding it.

**How to apply, from Compze's side:**
- **Compze takes Tessaging's packages at one version,** `CompzeTessagingVersion` in `CompzePackagesFromOtherRepositories.props`. Compze's own packages
  require it at a minimum, not exactly.
- **Work on Tessaging belongs to tessaging-head** (aigent:71d4bbe15b358fbca61f774bebb256d9)**.** Never change it from Compze: a workaround here gets a `todo:compze:` comment.
- **Tessaging's 21 pages are Compze.Tessaging's** since 2026-12-25, and it publishes them itself. The fproj Compze.Website
  (https://github.com/mlidbom/Compze.Website) builds compze.net from the pages each fproj publishes. Compze's are those on Teventive, type ids and
  serialized data: `src/Documentation-CoLocation.README.md`. When a Teventive page links to a page of Tessaging's that was renamed, `C-Build-Website` names it.
- **The stores' specifications** compose endpoints with Compze.Tests.Infrastructure.Endpoints, on Tessaging's public API alone.
- **The lab for several machines,** its `C-VM-*` commands and `dev_docs/hyperv-nat-network.md` are in Compze's history at `230d819620`, for Tessaging's
  head to take.
- **What Compze's memory held about Tessaging** is in `.aigents/memory` there, such as why exactly once, in order, must hold by construction, and what
  short-lived typermedia clients cost. tessaging-head rewrote it against the code of 2026-12-24. The originals are in Compze's history at `f60695f73e`.

Related: [[di-is-its-own-fproj]], [[compze-internals-is-its-own-fproj]].
