---
name: stale-nupkgs-diagnosis
description: How to recognize test failures caused by stale local packages in focused solutions — stack-frame line numbers fingerprint package-vs-source assemblies
metadata: 
  node_type: memory
  type: project
  originSessionId: ccfeb39f-048a-4567-84bb-e191fd0227ca
---

**Compze has had no focused solutions since 2026-12-24,** only `Compze.AllProjects.slnx`, which builds every project from
source. This applies again only to a solution that leaves projects out.

Focused `.slnx` solutions resolve absent projects as packages from `nupkgs/` (FlexRef), so behavior there can
lag `Compze.AllProjects.slnx` (all source) until `C-Pack` refreshes the feed. When a cross-package behavioral
dependency lands (e.g. 2026-07-14: `ForSet` contributions in Compze.Internals.Transport require the
Compze.DependencyInjection commit "Component sets now cross into child containers"), focused-solution runs
fail while AllProjects runs stay green.

**Why:** the same suite passing in AllProjects but failing in a focused solution/NCrunch is a stale-package
smell, not a code bug — check `nupkgs/` timestamps against the relevant commit before debugging code.

**How to apply:**
- Fingerprint the pasted stack trace: frames WITH `C:\Dev\Compze\src\...:line N` = built from source
  (ProjectReference); frames WITHOUT file/line = package assemblies. The package-side frame shapes may match
  OLD code (missing asserts, different lambda ordinals).
- Remedy: `C-Pack`, then rerun. Verified 2026-07-14: `StateAssertionFailedException` ("registered as a
  component set member — resolve it via ResolveSet") from `CreateChildContainerBuilder` in
  Compze.Typermedia.slnx was exactly this; repack fixed it with zero source changes.
