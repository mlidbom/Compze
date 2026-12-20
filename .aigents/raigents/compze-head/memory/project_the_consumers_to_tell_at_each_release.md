---
name: project-the-consumers-to-tell-at-each-release
description: "Which owner raigents I tell when the shared feed serves a Compze release: only those whose fproj uses one of its packages, each notice naming every version Compze requires from other repositories (since 2026-12-19 the other heads tell of their own releases)"
metadata:
  node_type: memory
  type: project
  originSessionId: 48f4f44e-0b8e-467c-b869-d482d7ff83e4
  modified: 2026-12-20T07:27:53.803Z
---

Since 2026-12-19 utilities-head, threading-head, di-head and dbpool-head tell the consumers of their own releases, Loynks
before a Threading tag included: I passed this list on to them.

**Each notice also names the consumer's own pins of Compze's packages that move to the new version,** by id, from its
`Directory.Packages.props`: Compze.Internals.SystemBX among them, which is Compze's own and so moves with every release.
Deskmancer read "raise every Compze line together" beside "versions from other repositories unchanged" as keeping
Compze.Internals.SystemBX at 0.78.0-alpha, and its restore refused (NU1109, 0.80.0-alpha, 2026-12-20).

**Each notice names every version Compze's packages require from another repository:** DbPool, Threading with
Interprocess and Testing, DI (from the first release after the DI swap), each Utilities family, as
`CompzePackagesFromOtherRepositories.props` sets them for `src/` (which pins Contracts, Unit and Underscore lower than
the tests do); a family only Compze's tests use is marked as setting no minimum. Agreed with di-head and cloyt-head on
2026-12-19: Cloyt pins all of them directly, and a pin below Compze's minimum fails restore with NU1605; Cloyt,
Deskmancer and JAStudio pin DI exactly and take it only with Compze, and loynks-head's confirmed set carries the
versions unchanged. Compze requires these at minimums, its own siblings exactly.

When the shared feed serves a release of Compze, I verify it myself, then tell the
owner raigent of **each fproj that uses one of the released packages**, by Peers, what is out and what it means for its
code. Never an owner whose fproj uses none of them (Magnus, 2026-12-18, on topic 3c0a862531d5422f97b9076340342a05:
"not to go bothering heads of fprojs about compze updates for packages that they do not use").

**Before telling, read what each uses:** the `Compze.*` lines of its `Directory.Packages.props`, as
`grep -oE 'Include="Compze\.[A-Za-z.]+"'` over each one in its checkout. What they used on 2026-12-18:

- **cloyt-head** (cloyt-owner-rep until 2026-12-19; aigent:f29a85303fb900000000000000000000), Cloyt: nearly every package, DbPool's and the
  MicrosoftSql and PostgreSql ones included, but not MySql.
- **deskmancer-head** (deskmancer-owner-rep until 2026-12-19; aigent:38af12778b2144849021ab92c652e719), Deskmancer: Tessaging, Teventive, Hosting, the
  serializer, DependencyInjection, Logging with Serilog, Threading with Interprocess, the utilities; no SQL, no
  DbPool, no memory image state store. GuestLeases pins Threading, Interprocess, Contracts, Underscore and Unit.
- **jastudio-head** (jastudio-owner-rep until 2026-12-19; aigent:a43b85ab188c4fda80d9225247c8f4d7), JAStudio: Tessaging, Teventive with the memory
  image state store and its MemoryPack cache, the serializer, DependencyInjection with its hosting extensions, Threading
  with Interprocess, the utilities; no Hosting, no SQL, no DbPool.
- **loynks-head** (loynks-owner-rep until 2026-12-19; aigent:fcc64a3b2648484d9a3d76689910d80c), Loynks: Compze.Threading, Compze.Must and
  Compze.xUnitBDD only. Cloyt consumes Loynks.

**Loynks hears of a Compze.Threading release before its tag is pushed,** with whether it breaks anything. Loynks caps
Threading below the next minor ([0.29.0, 0.31.0) since 0.2.2-alpha), and in 0.x we raise the minor for additions as
well as breaks, so each Threading minor needs a Loynks release before Cloyt can take it.

**Why:** 2026-12-17 I told loynks-owner-rep that Threading 0.30.0 needed no Loynks release. It did: Loynks 0.2.1-alpha
capped Threading at [0.29.0, 0.30.0), and Cloyt's upgrade waited for Loynks 0.2.2-alpha. 2026-12-18 I told
loynks-owner-rep of Tessaging 0.62.0-alpha, which Loynks doesn't use, because this memory said to tell all four each
time; it opened a topic to check, and Magnus asked me to stop.

**How to apply:** at each release, read each consumer's packages, and tell only those that use a released package, each
what concerns its own code: a breaking change, a workaround the release ends, what to check in its specifications.
Threading's releases, Loynks's notice before the tag included, are threading-head's since 2026-12-19. Add a consumer here when another fproj starts
taking Compze packages. See [[feedback-breaking-utilities-release-waits-for-compze]].
