# Changelog

All notable changes to Compze.Internals.Logging.Serilog will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No longer depends on Compze.Internals.SystemBX.

## 0.73.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.72.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.71.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.70.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.69.0-alpha

- **No longer depends on Compze.DependencyInjection,** which it never used.

## 0.68.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.65.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.13.1-alpha

- Uses Compze.Threading 0.30.0, which supports choosing a clock for condition waits.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Breaking: built against the packages that mark a bux BX, not CE:** BX marks a bux, our word for beautifying,
  simplifying extensions for another library. They are Compze.Internals.SystemBX 0.37.0-internal, which was
  Compze.Internals.SystemCE, and Compze.SystemBX 0.5.0-beta, which was Compze.SystemCE, with Compze.Unit 0.8.0 and the
  Threading family 0.29.0, released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). What code
  of yours that uses them renames:
  - `using Compze.SystemCE;` for `Unit` becomes `using Compze;`, needed only outside a namespace under `Compze`, and
    `using static Compze.SystemCE.UnitStatics;` becomes `using static Compze.UnitStatics;`.
  - The namespaces `Compze.SystemCE` and `Compze.Internals.SystemCE` become `Compze.SystemBX` and
    `Compze.Internals.SystemBX`, and each `CE` below them `BX`, such as `Compze.Internals.SystemBX.LinqBX`.
  - Their classes' `CE` becomes `BX`: `LazyCE` is `LazyBX`, `StringCE` is `StringBX`, and so on; `IAsyncLockCE` is `IAsyncLock`.
  Their changelogs list each.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.25.0-alpha (was 0.24.0-alpha), Compze.Internals.Logging 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Underscore 0.8.0 (was 0.7.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.24.0-alpha (was 0.23.0-alpha), Compze.Internals.Logging 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Underscore 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.DependencyInjection 0.23.0-alpha (was 0.22.0-alpha), Compze.Internals.Logging 0.12.0-alpha (was 0.11.2-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.22.0-alpha (was 0.21.0-alpha), Compze.Internals.SystemCE 0.34.0-internal (was 0.30.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.21.0-alpha (was 0.19.0-alpha), Compze.Internals.SystemCE 0.30.0-internal (was 0.22.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.19.0-alpha (was 0.15.0-alpha), Compze.Internals.Logging 0.11.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.20.0-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.15.0-alpha (was 0.9.0-alpha), Compze.Internals.Logging 0.10.0-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.8.0-internal), Compze.Threading 0.20.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.DependencyInjection 0.9.0-alpha (was 0.8.0-alpha), Compze.Internals.Logging 0.7.0-alpha (was 0.5.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.4.1-internal), Compze.Threading 0.12.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

### Changed
- `SerilogLogger` is replaced by `SerilogLogBackend`, which implements the `ILogBackend` of [Compze.Internals.Logging](https://www.nuget.org/packages/Compze.Internals.Logging/) 0.5.0-alpha. Choose it with `CompzeLogger.Backend = SerilogLogBackend.Global;`, which writes to Serilog's static `Log.Logger`, or with `SerilogLogBackend.WritingTo(serilogLogger)`, which replaces `SerilogLogger.Create(Type, Serilog.ILogger)`. Released in lockstep with Compze.Internals.Logging 0.5.0-alpha: upgrade the two together.
- Each event is written with Serilog's level-taking `Write`, so the level mapping is made in one place. Events carry the same properties as before: `SourceContext`, `CallerMember`, and `Activity` and `ActivityId` within an activity.

### Fixed
- `SerilogLogger.Create` captured Serilog's static `Log.Logger` when a logger was made, so a logger made before `Log.Logger` was assigned wrote to Serilog's silent default logger, and its lines were lost. `SerilogLogBackend.Global` reads `Log.Logger` for each line, so it makes no difference whether `Log.Logger` or `CompzeLogger.Backend` is assigned first.

## 0.4.1-alpha

- Released in lockstep with [Compze.Internals.Logging](https://www.nuget.org/packages/Compze.Internals.Logging/) 0.4.1-alpha. `SerilogLogger` extends that package's abstract `Logger`, so the two must be upgraded together — a backend compiled against a different core fails to load.

## 0.4.0-alpha

### Changed
- Version bumped in lockstep with `Compze.Internals.Logging` 0.4.0-alpha. `SerilogLogger` implements the two backend hooks the base `Logger` now requires — `CriticalInternal` (mapped to Serilog's `Fatal`) and `TraceInternal` (mapped to Serilog's `Verbose`) — so consuming applications MUST update this package and `Compze.Internals.Logging` together; a new core against this package at 0.3.2-alpha throws `TypeLoadException` at load because the old `SerilogLogger` lacks those implementations.

## 0.3.2-alpha

- Version bumped in lockstep with `Compze.Internals.Logging` 0.3.2-alpha. No changes to the Serilog integration itself.

## 0.3.1-alpha

### Changed
- `SerilogLogger` now enriches every log event with the ambient `System.Diagnostics.Activity.Current` (when one is set) as `Activity` (the operation name) and `ActivityId` properties, alongside the existing `CallerMember`. Logs emitted anywhere within a `StartActivity(...)` scope are correlated automatically; add `{Activity}` / `{ActivityId}` to your output template to render them.

## 0.2.0-alpha

### Added
- `SerilogLogger.Create(Type, Serilog.ILogger)` overload for wiring an explicit Serilog `ILogger` instance instead of reading from the global `Log.Logger`.

### Changed
- Structured property capture is now preserved end-to-end. Interpolated calls and explicit `(template, values)` calls forward to Serilog with the original template text and structured property values intact; Serilog's template cache and structured sinks (Seq, Elasticsearch, Application Insights, etc.) now see the named properties as intended. Previously the wrapper rendered every message to a string before handing it to Serilog, which defeated both the template cache and the structured-property pipeline.
- Plain non-interpolated string messages still pass through unchanged, with `{` / `}` escaped so Serilog does not attempt to parse holes that aren't there.

## 0.1.0-alpha.3

- Initial pre-release
