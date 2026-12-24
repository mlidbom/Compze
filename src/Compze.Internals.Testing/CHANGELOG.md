# Changelog

All notable changes to Compze.Internals.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.109.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.108.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.107.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.106.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.105.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.104.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.103.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.102.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.101.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.100.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.99.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.98.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.97.0-alpha

- **Requires Compze.Threading 0.32.1 and the packages built on 0.32. Raise them all in one move.** Compze.Threading 0.32.0
  was a binary break: a package built on 0.31 fails at run time on 0.32 wherever it awaits through `caf()`, and NuGet
  doesn't warn of it. The set: Compze.Threading.Interprocess 0.33.2-alpha, Compze.DependencyInjection 0.73.0-alpha, the
  Compze.Internals.Sql packages 0.83.0-alpha, Compze.UnitOfWork 0.81.0-alpha, Compze.SerializedData 0.3.0-alpha,
  Compze.Internals.Logging 0.76.0-alpha and Compze.Internals.TransactionsBX 0.79.0-alpha, and in tests Compze.Must 0.21.0,
  Compze.Threading.Testing 0.30.0-alpha and Compze.DbPool 0.42.0-alpha with its service tool.
  Code that names what these renamed renames it:
  - Compze.Threading: `IProcessLock.FindLastHolderDescription()`, `IProcessLockFamily.CreateLock(lockName)`, `NewGlobal` and
    `NewLocal` on `IMutex`, `IAwaitableMutex`, `IProcessShared` and `IAwaitableProcessShared`, `LockTimeoutException`,
    `ConditionWaitTimeoutException`, `TestingTaskRunner.Create(timeout)`, and `IAwaitableMonitor.New()` for the removed
    `WithDefaultTimeout()`.
  - Compze.DependencyInjection: its four classes of extension members end in `MI` where they ended in `CE`.
  - Compze.DbPool: `IDbPool.GetDatabase`, `IReservedDatabase.ShareReservation` and `ShareReservationAsync`, and the pool
    factories `IDbPool.NewMsSql()`, `NewPgSql()` and `NewMySql()`.
  See the [Compze.Threading changelog](https://github.com/mlidbom/Compze.Threading/blob/Compze.Threading/v0.32.1/src/Compze.Threading/CHANGELOG.md#0320).

## 0.96.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.95.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.94.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.93.0-alpha

- **Renamed for standard terms, with no change in behavior.** Replace each sname on the left with the one on the right:
  - `TestEnv.PerformanceTestsAssertTheirTimings` → `TestEnv.PerformanceTimingAssertionsEnabled`
  - the parameter `maxTries` of `TimeAsserter.Execute`, `ExecuteThreaded`, `ExecuteThreadedLowOverhead` and
    `ExecuteAsync` → `maxAttempts`

## 0.92.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.91.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.90.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.89.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.88.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.87.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.86.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.85.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.84.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.83.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.82.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.81.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.80.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.79.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.78.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.77.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.76.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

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

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.1-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.68.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.67.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.66.0-alpha

- **Breaking: `TestEnv` reads `COMPZE_MACHINE_SLOWNESS` and `COMPZE_PERFORMANCE_TESTS_STRESS_TEST_ONLY`,** which were
  `COMPOSABLE_MACHINE_SLOWNESS` and `COMPOSABLE_PERFORMANCE_TESTS_STRESS_TEST_ONLY`: rename them where you set them. It
  reads the old names no more.

## 0.65.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.64.0-alpha

- **Every Compze package now releases at one version, and requires the Compze packages it depends on at exactly that
  version:** each release publishes all of them. Upgrade them together, all to one version: NuGet refuses a mix of
  versions.

## 0.13.1-alpha

- Uses Compze.Threading 0.30.0 and Compze.Threading.Interprocess 0.30.0-alpha together.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.30.0 (was 0.29.0), Compze.Threading.Interprocess 0.30.0-alpha (was 0.29.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.13.0-alpha

- **Breaking: `StopwatchCE` is `StopwatchBX`,** its extensions of `Stopwatch` marked BX like every bux's.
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
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading 0.29.0 (was 0.28.0), Compze.Threading.Interprocess 0.29.0-alpha (was 0.28.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **`TestEnv.PerformanceTestsAssertTheirTimings`:** whether performance tests assert their timings, rather than run as stress tests only, as the environment variable `COMPOSABLE_PERFORMANCE_TESTS_STRESS_TEST_ONLY` says.

## 0.11.0-alpha

- Compze.Threading.Interprocess now releases independently. Its 0.28.0-alpha release requires exactly Compze.Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.13.0-alpha (was 0.12.0-alpha), Compze.Internals.SystemCE 0.36.0-internal (was 0.35.0-internal), Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Threading.Interprocess 0.28.0-alpha (was 0.27.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.10.0-alpha

- **Built against Compze.Contracts 0.8.0,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3), Compze.Internals.Logging 0.12.0-alpha (was 0.11.2-alpha), Compze.Internals.SystemCE 0.35.0-internal (was 0.34.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-alpha

- **Built against the Threading family 0.27.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.34.0-internal (was 0.30.0-internal), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha), Compze.Threading.Interprocess 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Built against the Threading family 0.26.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.30.0-internal (was 0.29.0-internal), Compze.Threading 0.26.0-alpha (was 0.24.0-alpha), Compze.Threading.Interprocess 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.2-alpha

- **Built against Compze.SystemCE 0.1.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), where the conveniences of Compze.Internals.SystemCE that it uses moved. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.29.0-internal (was 0.24.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.1-alpha

- Internal: compares through Compze.Internals.SystemCE's ordinal helpers. Nothing changes for consumers.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.24.0-internal (was 0.22.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.11.0-alpha (was 0.10.0-alpha), Compze.Internals.SystemCE 0.22.0-internal (was 0.20.0-internal), Compze.Threading 0.24.0-alpha (was 0.20.0-alpha), Compze.Threading.Interprocess 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Compze.Threading.Interprocess 0.20.0-alpha changes the file an interprocess object keeps, which this package keeps none of: the process locks it takes are as before. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.10.0-alpha (was 0.9.1-alpha), Compze.Internals.SystemCE 0.20.0-internal (was 0.19.1-internal), Compze.Threading 0.20.0-alpha (was 0.17.0-alpha), Compze.Threading.Interprocess 0.20.0-alpha (was 0.18.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.3-alpha

- **The text of `StopwatchCE.TimedThreadedExecutionSummary` shows the average time of an iteration on its Average line:** it showed the total there.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.18.0-alpha (was 0.17.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.2-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal), Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- **`TimeAsserter`'s turn between performance tests is a process lock opened over its file,** as Compze.Threading.Interprocess now opens one. The file is where it was, `Compze/Compze.TimeAsserter.PerformanceTestTurn.lock` in the temp directory, so performance tests of this version and earlier ones still take turns. Its holder records itself in `Compze.TimeAsserter.PerformanceTestTurn.lock.holder` beside it.
- **Requires newer minor versions of other Compze packages:** Compze.Threading.Interprocess 0.17.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- **Breaking:** The synchronous and asynchronous `PollAwait` and `TryPollAwait` methods now accept cancellation before the polling interval. The four `TimeAsserter` execution methods accept cancellation after the description, for the wait for the performance-test turn and the pauses between tries.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha), Compze.Threading.Interprocess 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.2-alpha

- **Internal: built against Compze.Internals.SystemCE 0.17.0-internal, which no longer has `caf()` and its awaitables:** they moved to Compze.Threading. The previous version fails at runtime beside it, with a `TypeLoadException` or `MissingMethodException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha), Compze.Threading.Interprocess 0.12.0-alpha (was 0.11.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.1-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.8.1-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.12.0-internal), Compze.Threading.Interprocess 0.11.3-alpha (was 0.8.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.4.0-alpha

- **`TimeAsserter.ExecuteAsync` no longer blocks a thread for as long as it runs.** It took the machine-wide performance-test lock, a system mutex, on a `Task.Run` thread, as only the thread that takes a mutex may release it, and waited there synchronously for the scenario, which stalled while the thread pool was busy. The turn is now Compze.Threading.Interprocess's `IProcessLock`, a file in `Compze` in the temp directory, which `ExecuteAsync` awaits and holds across the scenario's awaits. A performance test waits up to five minutes for its turn instead of two, and one that gives up says which performance test, in which process, holds it. The processes that share a temp directory share the turn: on Windows that makes it per user, where the mutex was per machine.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.12.0-internal (was 0.10.0-internal), Compze.Threading 0.14.0-alpha (was 0.13.0-alpha), Compze.Threading.Interprocess 0.8.0-alpha (was 0.7.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.1-alpha

- **Built against Compze.Internals.SystemCE's `TaskCE.RunAsync`, which was `TaskCE.Run`:** the released version calls the old name, which the new Compze.Internals.SystemCE no longer has, and would fail beside it with a `MissingMethodException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.10.0-internal (was 0.8.0-internal), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.3.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.7.0-alpha (was 0.6.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.7.0-internal), Compze.Threading 0.12.0-alpha (was 0.11.0-alpha), Compze.Threading.Interprocess 0.7.0-alpha (was 0.6.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.2.0-alpha

- `PollAwaitAsync` and `TryPollAwaitAsync`: polling for a condition in async code, holding no thread between evaluations. A synchronous poll in an async specification sleeps a thread-pool thread between evaluations, a thread the code under specification may need to run on.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.6.0-alpha (was 0.4.1-alpha), Compze.Internals.SystemCE 0.7.0-internal (was 0.4.0-internal), Compze.Threading 0.11.0-alpha (was 0.9.0-alpha), Compze.Threading.Interprocess 0.6.0-alpha (was 0.5.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.1.1-alpha

- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.1.0-alpha

- Initial pre-release
