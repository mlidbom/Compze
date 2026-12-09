---
name: project_logging_serilog_lockstep_versioning
description: "Compze.Internals.Logging and its Serilog backend package must be version-bumped + repacked in lockstep, or consumers crash with TypeLoadException."
metadata: 
  node_type: memory
  type: project
  originSessionId: 9771ebe2-6cc8-4231-bf12-5f4129025f02
  modified: 2026-11-10T20:40:16.743Z
---

`Compze.Internals.Logging.Serilog` implements the core's backend contract. Since 0.5.0-alpha (2026-11-10) that is
`ILogBackend` (one method, `Write(LogLine)`), implemented by the internal `LogBackendWritingToSerilog` behind the public
`SerilogLogBackend.Global` / `WritingTo(serilogLogger)`. Before 0.5.0 it was `SerilogLogger` extending the abstract
`Logger` (gone now, as is `ConsoleLogger` → `ILogBackend.Console`, and `CompzeLogger.LoggerFactoryMethod` →
`CompzeLogger.Backend`). **The Serilog backend is a separate package and must be bumped by hand.**

Any change to the backend contract — `ILogBackend`, or the shape of `LogLine` — is a **breaking change for every
backend package**. The 2026-07-08 instance: adding abstract `CriticalInternal` / `TraceInternal` to the old `Logger`.
If you bump only the core package's `<Version>` and leave the Serilog package's version unchanged, a consuming app pulls
the new core against a **stale cached** Serilog assembly and crashes at load with a `TypeLoadException` (then:
`Method 'CriticalInternal' ... does not have an implementation`). The loaded assembly version in the stack trace (e.g.
`0.3.2.0`) is older than the source, proving NuGet served a cached build.

**Why a same-version repack isn't enough:** NuGet caches by version, so the backend MUST get a **new version
number** to be picked up — re-`C-Pack`ing at the same version is served stale from cache.

**Fix / discipline:** bump the backend csproj `<Version>` to match the core (the Serilog CHANGELOG already
documents the lockstep releases), add its CHANGELOG entry, `C-Pack` (dev packs
get a unique `.dev.<timestamp>` suffix that busts the cache and wins the FlexRef `*-*` resolution), then
restore/rebuild the consumer. The consumer at `C:/Program Files/DeskmancerDevelopmentVersion/...` is an
installed build — it needs a rebuild + reinstall, not just a restore.

**An addition needs no lockstep:** what forces it is a change the backend's compiled code can't survive. A new member on
`LogLine` or the core, such as `LogLine.RenderedMessage()`, leaves the old Serilog backend working. Logging 0.8.0-alpha
was released without a Serilog release, and Magnus kept that call (2026-11-28): an empty Serilog version changes nothing.

The float-dependency (`*-*`, meaning `>=`) is what *allows* the skew: a new core satisfies old-backend's
`>= oldcore` constraint, so nothing forces the pair to move together. Lockstep-bump is the guardrail.

**Since 2026-11-10 the release enforces the binding half of it:** the post-release binding check
(`.github/scripts/PostReleaseBindingCheck/`, run by the release workflow, `C-SimulateRelease` and
`C-Publish-ToPendingReleaseFeed`) fails a release whose new core breaks nuget.org's newest backend. Verified on the
real case: Serilog 0.4.1-alpha against Logging 0.5.0-alpha reports `MissingType: type Compze.Internals.Logging.Logger
is missing`. It does nothing about the stale-cache half (same version repacked locally). See
[[project_typermedia_tessaging_split_status]] neighbours for other packaging notes.
