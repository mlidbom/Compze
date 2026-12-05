# Changelog

All notable changes to Compze.Threading.Interprocess will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/).

## 0.18.0-alpha

- **An interprocess object keeps its file mapped into memory for as long as an instance lives, so its reads and updates open no file.** Each read opened the file, and each update wrote a new file and renamed it over the old one. Where Windows Defender scans the folder, as it scans `%LOCALAPPDATA%`, each update and the read after it waited for a scan: 6 to 8 ms on a quiet machine, seconds under load. An update now writes the new value into the second of two slots in the file, then commits it in one 8-byte store, so a writer killed while writing still leaves the committed value.
- **Breaking: an interprocess object's file is in format version 3, which versions 0.17 and 0.18, of format version 2, refuse, as this version refuses theirs and the files of every earlier version,** with an `InterprocessObjectDeserializationException`. Processes of different format versions can't share an object's file: an object shared with applications built against other versions gets a file named by `IInterprocessObject.FileFormatVersion`, as Compze.Hosting's endpoint registry does. `ReplaceIfUnreadable` replaces a file an earlier version wrote.
- **The file reserves room for two values of `maxBytes`, plus a 16-byte header,** where the committed file and the staged one reserved room for one each. An instance given a larger `maxBytes` than the file has room for grows the file, and the instances that have it open map it again.
- **Another program that opens an object's file while an instance has it open must share it for reading and writing,** with `FileShare.ReadWrite`: `File.ReadAllBytes`, which doesn't, fails on Windows meanwhile.
- **`{file}.pending` is written only when the object creates its file,** and when `ReplaceIfUnreadable` replaces a file in a format this version can't read.
- **`IInterprocessObject.FileFormatVersion` is the version of the format this version keeps an interprocess object's file in: 2.** Versions of different formats refuse each other's files, so an object shared with applications built against other versions gets a file named by it, such as `state_f{FileFormatVersion}.mmf`. It is read when the application runs, so it is the format of the version the application runs on, which may be newer than the one it was built against. It changes only when the format does.
- **An `InterprocessObjectDeserializationException` for a file of another format names that file's format version and this version's,** and says whether an earlier or a later version wrote it.

## 0.17.1-alpha

- **Awaits through `caf()` from Compze.Threading,** where it moved from Compze.Internals.SystemCE. Code of yours that calls `caf()` needs `using Compze.Threading.Tasks;` once this upgrade brings the new Compze.Internals.SystemCE. Nothing else changed.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.19.0-internal (was 0.18.3-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.0-alpha

- **Breaking: an awaitable mutex, an awaitable process-shared value, an interprocess object and a process lock are each opened over a `FileInfo`, which is all that identifies them,** in place of a name and a directory: `IAwaitableMutex.Global(file, …)`, `IAwaitableProcessShared.Global(file, shared, …)`, `IInterprocessObject.NewGlobal(file, serializer, createDefault, maxBytes, …)` and `IProcessLock.New(file)`. Every process on the machine that opens one over the same file shares it, and different files share nothing. Two spellings of one path, such as a relative one and an absolute one, or on Windows one in other capitals, are one file. Before, the mutex was named by the name alone, so one name in two directories was one lock with two signals; and an interprocess object's name became a file name by replacing what a file name can't hold with `_`, so `a\b` and `a_b` were one object.
- **Breaking: the variants scoped to a login session are removed:** `IAwaitableMutex.Local`, `IAwaitableProcessShared.Local` and `IInterprocessObject.NewLocal`. Every process that can reach a file shares it, so a lock scoped to a login session, on Unix to a shell, was a second lock over the same file. `IAwaitableMutex.IsGlobal` and `IAwaitableMutex.Name` go with them. `IMutex` and `IProcessShared`, which keep no files, are unchanged.
- **The files beside the one given:** an awaitable mutex's file is its signal. An interprocess object's file is its state, its signal is `{file}.signal`, and the value it stages before publishing it `{file}.pending`. A process lock's file is the lock, and its holder describes itself in `{file}.holder`, where it was `{name}.holder`.
- **Breaking: an interprocess object's file begins with its format, which no earlier version can read, and it refuses a file an earlier version wrote,** with an `InterprocessObjectDeserializationException`: a process of an earlier version locks the file by another mutex, so the two versions must never share it. Give the object a file no earlier version opens, as Compze.DbPool and Compze.Hosting do. `ReplaceIfUnreadable` replaces a value an earlier version wrote, which that version then refuses in turn. Each file reserves eight bytes of header, where it reserved four.
- **Processes that share an awaitable mutex or an awaitable process-shared value must move to this version together:** a process of an earlier version locks by a mutex named after the name it was given, whatever the file, so the two versions no longer exclude each other. A process lock is the exception: its file is the lock in both versions, so they exclude each other, though each reads only the holder description its own version writes.

## 0.16.4-alpha

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.16.3-alpha (was 0.16.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.3-alpha

- If restoring outer locks after a `Thread.Interrupt` times out, `TakeLockTimeoutException` now identifies the interrupted condition wait in its diagnosis.
- Disposing a lost update scope now wakes waiters on changes it made before its condition wait. The scope leaves fresh acquisitions alone.
- If opening an `IAwaitableMutex` fails after its signal file was opened, both `Local` and `Global` now release the file before propagating the exception. On Windows the caller can immediately delete the directory.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.16.2-alpha (was 0.16.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.2-alpha

- **On Windows a plain reader of an `IProcessLock` file can stay open while another process takes the lock.** The holder opens `{name}.lock` for reading and takes an OS byte-range lock. Its description now lives in `{name}.holder`, as on Unix. Earlier and current Windows holders still exclude each other. An earlier version reads only the old description in `{name}.lock` and may report a previous holder or no description.

## 0.16.1-alpha

- Cancelling a synchronous `IAwaitableMutex` condition wait lets a caller that entered without a lock leave while another thread or process still holds the mutex. A caller that entered with locks regains those levels before receiving cancellation.
- Restoring the caller's lock levels is bounded by `LockTimeout`. If restoration times out, `TakeLockTimeoutException` identifies that wait. If restoration is interrupted, `ThreadInterruptedException` propagates. In either case, the caller has lost its locks and can unwind the old scopes safely, even after a fresh acquisition.
- If the abandonment callback throws while `IMutex` is acquiring an abandoned mutex, the mutex is released and the original exception propagates.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.16.1-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-alpha

- **Breaking: `IInterprocessObject<T>.Replace` is `ReplaceIfUnreadable`, which writes only while the content can't be read.** Two processes that both failed to read the object could both call `Replace`, and the second overwrote what the first had just written. Under the object's mutex, `ReplaceIfUnreadable` writes nothing and returns null when the content can be read, so null always means nothing was written; otherwise it keeps the unreadable bytes beside the object's file, as `Replace` did, writes the value and returns the kept file's path. A deleted object holds nothing unreadable: it writes nothing and returns null, where `Replace` wrote the value. To write over content that can be read, update the object.

## 0.15.0-alpha

- **`IInterprocessObject<T>.Replace(T value, CancellationToken cancellationToken = default, LockTimeout? timeout = null)` lets a consumer start over after a read failed:** it writes the value under the object's mutex whether or not the current content can be read, published whole as an update is. Content it can't read it first keeps in a new file beside the object's file, and returns that file's full path; it returns null when nothing needed keeping. Unlike `Delete()` and a new instance, it is one step, so no other process finds the object missing in between.
- **Breaking: `IInterprocessObject<T>` is invariant in `T`,** as `Replace` takes a `T`. An `IInterprocessObject<Derived>` no longer converts to `IInterprocessObject<Base>`. It still converts to `IAwaitableProcessShared<Base>`, which has every member that reads and updates the object.
- **`InterprocessObjectDeserializationException.FilePath`** is the full path of the file whose bytes could not be read.

## 0.14.0-alpha

- **Breaking.** Remove the `CorruptionAction` argument from `IInterprocessObject.NewGlobal` and `NewLocal`. A failed read preserves the committed bytes and throws `InterprocessObjectDeserializationException` with the file path and original error.
- Updates publish a complete file even if a writer is killed. Close all instances using the previous memory-mapped implementation before upgrading processes that share an object. `Delete()` now takes the object's mutex and reports any deletion failure.
- Put access restrictions on the directory holding the object. Staging and replacement files inherit the directory's access policy. Every writer needs permission to create and replace files there.

## 0.13.0-alpha

- **Breaking for code that shares a value type.** `IProcessShared<TShared>`, `IAwaitableProcessShared<TShared>` and their `Global` and `Local` factories now require `where TShared : class` so callbacks can mutate the shared object.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.18.0-internal (was 0.17.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.12.0-alpha

- **A pause between polls that a thread outside the thread pool cancels goes on on the thread pool,** in `IAwaitableMutex`'s async condition waits and `IProcessLock`'s async takes. Cancelling runs the token's callbacks inside `CancellationTokenSource.Cancel()`, and until now the code after the pause ran there, on the cancelling thread, up to the next await, which went on on the thread pool.
- **Breaking: `ISignalPollingPolicy` is internal, and the factories no longer take one:** `IAwaitableMutex.Global` and `.Local`, `IAwaitableProcessShared.Global` and `.Local`, and `IInterprocessObject.NewGlobal` and `.NewLocal` lose their `signalPollingPolicy` parameter, which no caller passed. Every wait polls as the default policy did: eagerly as it starts, then ever less often, until its polls are 50 milliseconds apart. A call that passed `signalPollingPolicy: null` drops it; one that passed `onAbandonedMutex` by position passes it one place earlier.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.17.0-internal (was 0.16.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.15.0-alpha (was 0.14.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.3-alpha

- **Internal: its awaits go through `caf()`,** which resumes on the thread pool in Compze.Internals.SystemCE 0.16.0-internal, which this version requires. What they await completes on thread-pool threads already, so nothing behaves differently.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.16.0-internal (was 0.15.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.2-alpha

- **`IProcessLock.LastHoldersDescription()` of a lock no holder has ever taken is null on Windows too,** as it was elsewhere and as its documentation says. It threw a `FileNotFoundException` there.
- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.15.0-internal (was 0.14.0-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.11.1-alpha

- **Requires newer minor versions of other Compze packages:** Compze.Internals.SystemCE 0.14.0-internal (was 0.12.1-internal). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.14.1-alpha (was 0.14.0-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.11.0-alpha

- **`IProcessSemaphore` and `IProcessSemaphoreHold` are gone.** The semaphore came in 0.9.0-alpha for the one program that used it, whose first real load found a flaw within the day: a take waited behind takes that were only finishing. Compze.Threading.Interprocess holds only synchronization primitives that are well thought out, stable and tested for every consumer, so that program now has a semaphore of its own, built on `IProcessLock` and `IInterprocessObject<T>`. To upgrade, build what you need on those two, as it did, or keep to 0.9.0-alpha or 0.10.0-alpha.

## 0.10.0-alpha

- **`IProcessLock.LastHoldersDescription()` says who holds the lock,** for whoever is refused it and says so in words of its own: what the holder that took it last wrote of itself, what for, which process, on which machine and since when, in the words a `Take` that gives up says it in. Null if no holder has written it yet.
- **Internal: the interprocess signal is Compze.Threading.Interprocess's own again,** now that Compze.Teventive.MemoryImageStateStore no longer tells other memory images of its commits.

## 0.9.0-alpha

- **`IProcessSemaphore`: a counting semaphore between processes, whose units belong to their holders.** `IProcessSemaphore.New(name, units, directory)` makes it, and every process that makes one of the same name in the same directory has the same semaphore. `TryTake`, `Take`, `TryTakeAsync` and `TakeAsync` take a number of its units for a purpose, waiting at most a `WaitTimeout`, and return an `IProcessSemaphoreHold`, which any thread may dispose to release them. `DescribeHoldersAndWaiters` says who holds units and who waits for them, for a holder that tells of a long wait.
  - **A take of several units takes them all, or none,** so two holders never each hold a part of what the other needs, and **takes are served in the order they came,** so a take of many units isn't starved by takes of few: a take waits while an earlier one waits, even when there are units enough for it.
  - **The operating system releases the units of a holder whose process dies, and a take whose process dies waiting gives up its place,** so a crashed or killed process never leaves units held, nor the takes after it waiting. Windows' named `Semaphore` has no holders: units a dead process held are gone until it is made anew.
  - **A `Take` that gives up throws a `TimeoutException` saying who holds the units and who waits ahead:** how many units, what for, which process, and since when.
  - **Each unit is a lock file, held as an `IProcessLock`'s is,** and the waiting takes are in a queue in an `IInterprocessObject<T>` beside them. A release ends the waits at once; the death of a holder or of a waiting take tells nothing, so a waiting take also looks every second.
  - **All who use a semaphore at once use the same number of units:** one made with another number takes units only once none are held or waited for, and from then on the semaphore has that number; else its take throws an `InvalidOperationException`.
- **`IInterprocessObject<T>`, an object shared between processes, is here now, in the namespace `Compze.Threading.Interprocess.ResourceAccess`, beside the `IAwaitableProcessShared<T>` it extends.** It came from Compze.InterprocessObject, which is retired: it has no versions after 0.10.0-alpha. With it came `IInterprocessObject` (its factory), `IInterprocessObjectSerializer<T>` and `IInterprocessObjectSerializer` (the factory of its JSON serializer), and `CorruptionAction`, unchanged but for their namespace, which was `Compze.InterprocessObject`. To upgrade, replace a reference to Compze.InterprocessObject with one to this package, and `using Compze.InterprocessObject;` with `using Compze.Threading.Interprocess.ResourceAccess;`. The package now depends on Compze.Internals.SystemCE, as Compze.InterprocessObject did.

## 0.8.0-alpha

- **`IAwaitableMutex`'s condition waits time their `WaitTimeout` by `Stopwatch`, not by the system clock,** as `IAwaitableMonitor`'s are in Compze.Threading: setting the clock no longer shortens or lengthens a wait, nor the polling schedule between its signals.
- **`IProcessLock`: a lock between processes that belongs to its holder, not to a thread.** `IProcessLock.New(name, directory)` makes it, and every process that makes one of the same name in the same directory has the same lock. `TryTake`, `Take`, `TryTakeAsync` and `TakeAsync` take it for a purpose, waiting at most a `WaitTimeout`, and return an `IProcessLockHold`, which any thread may dispose to release it. So async code can hold it across awaits, and an xUnit fixture can take it as it is created and release it as it is disposed, which a lock on an `IMutex` can't do: only the thread that took a mutex may release it. The operating system releases the lock when its holder's process dies, so a process that crashed or was killed never leaves it held. A `Take` that gives up throws a `TimeoutException` saying what the lock is held for, by which process, and since when. The async takes hold no thread while they wait.
  - **The lock is a file in the directory,** which its holder keeps open: on Windows shared for reading, so that a virus scanner or an indexer reading it keeps no holder out; on Linux and macOS locked with `flock`, and there taking it checks that the file keeps a second holder out, and throws if it doesn't, as when .NET's file locking is turned off. Nothing may delete the file while it can be held.
  - **A wait tries every 50 milliseconds,** so the lock isn't fair: whoever tries first after a release takes it. Nor is it reentrant: a second take waits for the first hold, even on the same thread.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.2-alpha

- **`IMutex.Global` is shared by every user's processes on Unix again, as its documentation says.** Since .NET 11, and 8.0.32, 9.0.21 and 10.0.13, .NET scopes a named mutex on Unix to its user unless told otherwise, so processes of different users each had a mutex of their own. Every process that shares a global mutex on Unix must use this version or a later one: an earlier one's mutex is its user's own. Its documentation now repeats .NET's warning that on Unix such a mutex should be shared only between users who trust each other.

## 0.7.1-alpha

- **Internal: the interprocess signal Compze.Teventive.MemoryImageStateStore needs to tell the memory images on a machine that another has committed.**
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-alpha

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.0-alpha

- **`IAwaitableMutex` implements the async condition waits** that Compze.Threading 0.11.0-alpha adds to `IAwaitableCriticalSection`: `TryAwaitAsync`, `TryUpdateWhenAsync`, `ReadWhenAsync` and `UpdateWhenAsync`. They poll the cross-process signal on the same `ISignalPollingPolicy` schedule as the synchronous waits, but sleep between polls with `Task.Delay`, so no thread is held while they wait. They probe for an abandoned mutex once a second, as the synchronous waits do, and when the wait timeout expires they evaluate the condition once more before giving up.
- **Fixed: a synchronous condition wait on an `IAwaitableMutex` gave up without evaluating its condition once more when its wait timeout expired.** A condition that had become true without an update to wake the wait, such as state changed outside the update lock, was reported as a timeout. Now it evaluates the condition once more first, as the in-process monitor's waits always have, so a wait that times out has seen its condition false.
- **`IAwaitableProcessShared<T>` implements the async condition waits** Compze.Threading 0.11.0-alpha adds to `IAwaitableShared<T>`, on its `IAwaitableMutex`.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.11.0-alpha (was 0.9.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.5.1-alpha

- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.5.0-alpha

Extracted from Compze.Threading 0.7.0-alpha into its own package so the young cross-process tier can version
independently of the mature in-process one. The code is unchanged by the extraction; namespaces are unchanged
(`Compze.Threading.Interprocess`). It starts at 0.5.0-alpha to reflect the maturity of the extracted code rather than resetting to a fresh 0.1.0. History before the extraction lives in the Compze.Threading changelog.

### Added

- **`IAwaitableMutex` — `Monitor.Wait` semantics across processes.** The full `IAwaitableCriticalSection` model (read/update locks, `TakeReadLockWhen(condition)`, `TakeUpdateLockWhen(condition)`, `TryTake*` variants) across process boundaries, backed by a system `Mutex` and a file-based change-counter signal. Releases all lock nesting levels while waiting and reacquires on signal, exactly like `Monitor.Wait`. `Global` (cross-session) and `Local` (single-session) variants.
- **`IMutex`** — a cross-process `ICriticalSection` backed by a named system `Mutex`, with `Global`/`Local` variants, cancellation-token support, abandoned-mutex recovery, and the same dual-stack-trace deadlock diagnostics as the in-process locks.
- **`IProcessShared<T>` / `IAwaitableProcessShared<T>`** — pair a shared object with a cross-process mutex for coordinating access to external resources (files, ports, databases) across processes.
- **`ISignalPollingPolicy`** — pluggable poll scheduling for cross-process condition-waits, trading signal-detection latency against CPU power draw. Adaptive backoff by default, capped at 50 ms.

### Depends on

- **Compze.Threading** for the shared `ICriticalSection` / `IAwaitableCriticalSection` / `IShared` / `IAwaitableShared` abstractions and the lock infrastructure both the in-process and cross-process implementations share.
