# Changelog

All notable changes to Compze.Internals.Logging will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No longer depends on Compze.Internals.SystemBX.
- **Breaking: `CompzeLogger.WarningWriterFor` is gone.** Compze.Internals.Sql, the library it was for, logs through `CompzeLogger`
  again.

## 0.73.0-alpha

- `CompzeLogger.WarningWriterFor(Type)`: writes a warning, with the exception that caused it if there was one, as that type's
  logger, for a library that takes where to write its warnings as a delegate.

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

- No changes of its own: every release publishes all of Compze's packages.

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

## 0.14.0-alpha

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
- **Requires newer minor versions of other Compze packages:** Compze.Underscore 0.8.0 (was 0.7.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- The minimum Compze.Underscore version is now its first release without a pre-release marker, 0.7.0.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Underscore 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.Internals.SystemCE 0.35.0-internal (was 0.29.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- Internal: compares through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.20.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **Breaking: Compze's log lines go to standard error unless the host chooses another backend.** `CompzeLogger.Backend` starts as `ILogBackend.StandardError`, which writes each line as the console backend did, to standard error instead of standard output. Log lines are a program's diagnostics: on standard output they came between a console program's result, such as the JSON a script reads from it. A program that wants them on standard output assigns `CompzeLogger.Backend = ILogBackend.StandardOutput;` at startup.
- **Breaking: `ILogBackend.Console` is now `ILogBackend.StandardOutput`,** which names the stream it writes to.
- **Fixed: an error logged with an exception labels the exception's message `Message:` again,** where a rename had made it `Tessage:`.

## 0.10.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.20.0-internal (was 0.19.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.17.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Breaking: `ExceptionLogger.ExceptionsAndRethrow` is removed,** which logged an exception with an empty message and threw it on. An exception that goes on up is reported where it is caught, so logging it on the way logs it twice; where it must be logged on its way, `try { … } catch(Exception exception) { log.Error(exception, "what failed"); throw; }` says what failed as well.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.16.0-internal (was 0.15.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **`LogLine.RenderedMessage()` gives a line's message as text:** its template's holes filled with their values, each aligned and formatted as its hole says, and its doubled braces made one. It's for an `ILogBackend` that writes text rather than templates, such as one writing a log file of its own. Until now each such backend had to render the template itself, as the console backend did, privately.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.15.0-internal (was 0.8.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.8.0-internal (was 0.6.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

### Added
- An error can be logged without an exception: `ILogger.Error(string message)`, `Error(string template, object?[] values)` and `Error($"…")`, the same overloads `Warning` and `Critical` have. Until now every `Error` overload took an exception, so code logging an error with no exception behind it had to make one up.
- `logger.Error()`, the `ILevelLogger` for the `Error` level, which was the only level without one.

### Changed
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.6.1-internal (was 0.4.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

### Fixed
- A logger made before the host chose its logging backend wrote to the console for good, without a word. `CompzeLogger.For<T>()` and `this.Log()` made each type's logger once, from whatever `CompzeLogger.LoggerFactoryMethod` returned at that moment, so a type touched before logging was configured — through a `static readonly` logger field, or by logging — logged to the console for the rest of the process. Loggers now hold no backend: each line goes to the `CompzeLogger.Backend` current when it is written, so a logger can be made at any time, a `static readonly` logger field included.
- The console backend printed the doubled braces of an interpolated message with no holes as they were (`$"literal {{x}}"` printed `literal {{x}}`). It now prints single braces.

### Changed
- The logging backend is its own concept, separate from the `ILogger` code logs through: `ILogBackend`, with one method, `Write(LogLine)`. A `LogLine` carries the line's level, the type its logger was made for, the member that logged it, its message template and values, and its exception. Writing a backend means implementing `ILogBackend`; the level and suppression checks are made before a line reaches it.
- The process's backend is `CompzeLogger.Backend`, which replaces `CompzeLogger.LoggerFactoryMethod`: `CompzeLogger.Backend = SerilogLogBackend.Global;` instead of `CompzeLogger.LoggerFactoryMethod = SerilogLogger.Create;`. It defaults to `ILogBackend.Console`.
- A message logged as plain text reaches the backend as a message template with its braces doubled and no values, the same shape as every other line.

### Removed
- The abstract `Logger` base class, which backends used to extend: implement `ILogBackend` instead.
- `ConsoleLogger`: the console backend is `ILogBackend.Console`.

## 0.4.1-alpha

- `LevelLogger`'s implementation moves below `_private`; the logging vocabulary keeps its public shape.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.4.0-alpha

### Added
- A full logging surface for the two extreme levels, which previously existed only as threshold values with no way to emit at them: `ILogger.Trace` / `Critical` overloads, `TraceLogInterpolatedStringHandler` / `CriticalLogInterpolatedStringHandler`, `ILevelLogger` views (`logger.Trace()` / `logger.Critical()`), and rendering in both the `ConsoleLogger` (`TRC` / `CRT`) and `SerilogLogger` backends. `Trace` (below `Debug`) is for very-high-volume events that would otherwise drown `Debug`; `Critical` (above `Error`) is the "wake a human" tier. `Critical` mirrors `Warning` (with and without an exception); `Trace` mirrors `Debug`.

### Changed
- Renamed the two extreme `LogLevel` members to the `Microsoft.Extensions.Logging` vocabulary: `Verbose` → `Trace`, `Fatal` → `Critical`.
- `LogLevel`'s numeric values now ascend with severity (`Trace` = 0 … `Critical` = 5), matching `Microsoft.Extensions.Logging.LogLevel` and syslog — previously they descended. A configured `LogLevel` is a *minimum severity* floor, so `IsEnabled` is now `level >= configuredLevel`. Behavior at every named level is unchanged; only code that compared raw `LogLevel` magnitudes would be affected, and there is none.
- The `SerilogLogger` backend maps Compze's `Trace` to Serilog's `Verbose` and Compze's `Critical` to Serilog's `Fatal` (the frameworks name these two levels differently; the translation is confined to that backend).

## 0.3.2-alpha

### Changed
- Renamed the region-timing spans `Time` / `TimeAsync` to `ExecutionTime` / `ExecutionTimeAsync`, so the call reads as a verb supplied by the logger: `Log.ExecutionTime(() => Decode(path))`.

### Added
- `MethodExecutionTime` / `MethodExecutionTimeAsync`: time the enclosing method as a whole, labelled with the method's name (defaulted from `[CallerMemberName]`), so `void Render() => Log.MethodExecutionTime(() => { ... });` instruments a method without changing a line of its body. Delegate, async, and `using`-scope forms.

## 0.3.1-alpha

### Added
- `Time` / `TimeAsync` timing spans on `ILevelLogger`: wrap a delegate (the operation's source text becomes the label) or open a `using` scope to log how long a region of code takes. Each span logs a "started" line and a "took N.Nms" line, prefixed with an ancestry path (`#root/#parent/#self`) so nested and interleaved spans stay unambiguous; the duration is captured as a structured `elapsedMs` property. Faults are logged with the exception type and re-thrown. Disabled levels allocate nothing.
- `StartActivity` / `IActivityScope`: trace a named, ongoing process as a whole, backed by `System.Diagnostics.Activity`. Logs an "activity started" line and makes the activity the ambient `Activity.Current`, so every line logged by any logger during the scope — across awaits and threads — is tagged with the activity name (`Activity`) and a unique id (`ActivityId`) with no handle threading. Supports repeatable `LogElapsed(milestone)`, `Fail(exception)` (sets the activity's status to error), and a completion-or-failure line with total elapsed time on dispose.
- `IActivityScope.MakeCurrent()`: re-establishes a held activity as the ambient `Activity.Current` for a `using` scope, so lines logged on a path that did not inherit it — a later dispatcher turn, a timer tick, a fresh callback — are tagged with the activity. Closes the auto-tagging gap for flows that span multiple dispatcher turns.

### Removed
- The provisional `LogMethodEntryExit` / `LogMethodExecutionTime` / `LogEntryExit` extension methods, superseded by the `Time` family.

## 0.2.0-alpha

### Added
- Structured logging via C# interpolated string handler overloads on `ILogger` and `ILevelLogger`. Existing call sites that use `$"..."` syntax now silently gain structured property capture — values inside holes become named properties (captured from the C# expression text via `CallerArgumentExpression`), and the original template text is preserved end-to-end.
- `bool IsEnabled(LogLevel)` on `ILogger`.
- Explicit `(string template, object?[] values, ...)` overloads on each level for callers that need to pass a non-interpolated template.

### Changed
- When a level is disabled (or `LoggingSuppressed` is active), expressions inside interpolation holes are no longer evaluated. Previously every interpolated string was fully formatted at the call site before the level check ran; now the level check happens in the handler constructor and skips both formatting and any work inside the holes.
- The handler-based call path is allocation-free on disabled calls, and on enabled calls reuses a thread-local `StringBuilder` from a small pool.
- `ConsoleLogger` is now `public` (previously internal) so it can be constructed directly without going through the global `CompzeLogger.LoggerFactoryMethod`.
- `ConsoleLogger` now renders Serilog-style templates with format specifiers (`{x:F1}`), alignment (`{x,8}`), and brace-escaping (`{{`, `}}`). Numeric formatting uses `CultureInfo.InvariantCulture` so log output is locale-independent.
- The internal `Logger.*Internal` abstract method signatures changed from `(string message, string caller)` to `(string template, object?[]? values, string caller)`. Affects only custom backends that derive from `Logger`.

## 0.1.0-alpha.3

- Initial pre-release
