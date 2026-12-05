# Changelog

All notable changes to Compze.Threading.Testing will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.9.2-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.2-internal), Compze.Threading 0.17.0-alpha (was 0.16.2-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.1-alpha

- Synchronous `TestingTaskRunner.Dispose` observes completed actors and enforces its timeout while every thread-pool worker is occupied. Dedicated actors can finish and their failures still reach the caller.

## 0.9.0-alpha

- **Breaking:** Gate condition waits, single-pass controls, gated executions and exclusive section access accept cancellation tokens. A cancelled visitor leaves the queue without counting as passed. The parameterless visitor methods remain available as callbacks.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal), Compze.Threading 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.2-alpha

- **Internal: built against Compze.Internals.SystemCE 0.17.0-internal, which no longer has `caf()` and its awaitables:** they moved to Compze.Threading. The previous version fails at runtime beside it, with a `TypeLoadException` or `MissingMethodException`. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.9.0-alpha (was 0.8.1-alpha), Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal), Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.1-alpha

- **Internal: built against Compze.Internals.SystemCE 0.16.0-internal, whose `caf()` resumes on the thread pool,** which this version requires. The version before fails at runtime against that SystemCE, whose `caf()` returns an awaitable of Compze's own.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.8.1-alpha (was 0.7.0-alpha), Compze.Internals.SystemCE 0.16.0-internal (was 0.10.0-internal), Compze.Threading 0.14.1-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.8.0-alpha

- **Breaking: `TestingTaskRunner.Run` is now `Start`, and returns nothing,** since the runner observes each actor's task itself, and throws its failure on dispose. A test that awaits one actor itself runs it with the new `RunAsync`, which returns its task, and which the runner observes too. Microsoft.VisualStudio.Threading.Analyzers warned of each call to `Run` that discarded its task (VSTHRD110), and beside `RunAsync`, a `Run` would read as its blocking twin, to readers and the analyzers alike.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.10.0-internal (was 0.8.0-internal), Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.7.0-alpha (was 0.6.0-alpha), Compze.Internals.SystemCE 0.8.0-internal (was 0.7.0-internal), Compze.Threading 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **Every wait has an async counterpart that holds no thread while it waits.** A test that waits synchronously parks its thread for as long as it waits, and in an async test that is a thread-pool thread, one the code under test may need to run on: on a machine with few processors, enough such waits starve the pool. `IThreadGate` gains `TryAwaitAsync`, `ExecuteWithExclusiveLockWhenAsync`, `AwaitLetOneThreadPassThroughAsync`, `AwaitAsync`, `AwaitClosedAsync`, `AwaitQueueLengthEqualToAsync`, `TryAwaitQueueLengthEqualToAsync`, `AwaitPassedThroughCountEqualToAsync` and `TryAwaitPassedThroughCountEqualToAsync`. `IGatedCodeSection` gains `LetOneThreadEnterAndReachExitAsync` and `LetOneThreadPassAsync`. They return plain tasks, so they don't chain the way the synchronous methods do.
- **Async code under test passes through a gate without holding a thread:** `IThreadGateVisitor.AwaitPassThroughAsync`, and `IGatedCodeSection.ExecuteAsync`. Sync and async passes queue at the same gate and pass the same way. The post-pass-through action runs in the caller's execution context, so an ambient transaction that flows across awaits is the caller's there too.
- **`TestingTaskRunner` runs an action on a dedicated thread instead of a thread-pool thread,** since what a test runs there typically blocks, at a gate or in the code under test. It also gains `Run(Func<Task>)` for async functions, which run on the thread pool: before, an async lambda bound to `Run(Action)` and ran as an `async void` the runner could neither await nor see fail.
- **A gate's timeout names the condition it waited for and the thread pool's state,** along with the gate's own, so a timeout caused by a starved pool says so.
- Breaking only for code that implements `IThreadGate`, `IThreadGateVisitor` or `IGatedCodeSection` itself.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.Logging 0.6.0-alpha (was 0.2.0-alpha), Compze.Internals.SystemCE 0.7.0-internal (was 0.2.1-internal), Compze.Threading 0.11.0-alpha (was 0.5.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.0-alpha

- Refactoring the public API
- README updates
- Doc comments on every public type and method

## 0.2.1-alpha

- update to the latest Compze.Threading

## 0.2.0-alpha.1

Refactoring.

## 0.1.0-alpha.1

- Initial pre-release
