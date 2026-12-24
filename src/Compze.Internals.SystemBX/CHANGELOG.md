# Changelog

All notable changes to Compze.Internals.SystemBX, named Compze.Internals.SystemCE up to 0.36.1-internal, will be
documented in this file.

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

- **Fixed: `Type.GetFullNameCompilable()` writes arrays as C# does.** It wrote .NET's own name for them: an array of a
  generic type had the versions of assemblies in its name, where it is now
  `System.Collections.Generic.List<System.String>[]`, and an array of arrays had its dimensions in reverse order.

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
  - `IFailuresReportedOncePerRun` → `IDeduplicatingFailureReporter`
  - `IFailuresReportedOncePerRunForEach<TThing>` → `IDeduplicatingFailureReporter<TKey>`
  - `ARoundSucceeded()` on both → `ReportSuccess()`, and `Forget(thing)` → `Reset(key)`
  - the parameters `reportAFailure` and `reportTheRecovery` of both `New` factories → `onFailure` and `onRecovery`
  - `ProcessIdentity.OfCurrentProcess` → `ProcessIdentity.Current`
  - `IAsyncLock.SetTimeToWaitForStackTrace(timeToWaitForStackTrace)` → `SetStackTraceFetchTimeout(timeout)`
  - `CollectionsBX.GenericBX.ReadonlyCollectionsBX` → `ReadOnlyCollectionsBX`
  - the parameter `theString` of `StringBX.Pluralize` → `singular`
- **The factory of `IDeduplicatingFailureReporter<TKey>` moved:** `IFailuresReportedOncePerRunForEach.New<TThing>(…)`
  is now `IDeduplicatingFailureReporter.New<TKey>(…)`, beside the factory of the reporter without keys. The interface
  that held only that factory is gone.
- **Removed `EnumerableBX.ChopIntoSizesOf(size)`.** Use .NET's `Enumerable.Chunk(size)`, which splits a sequence into
  arrays of that size in the same way.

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

- **The helpers for `System.Transactions` moved to the package Compze.Internals.TransactionsBX,** which
  Compze.Infrastructure releases: `TransactionScopeBX`, `TransactionBX`, `VolatileTransactionParticipant`,
  `VolatileLambdaTransactionParticipant`, `AsyncWorkBeforeCommit` and `Testing.TransactionInterceptorExtensions`. A code
  file that uses them changes `using Compze.Internals.SystemBX.TransactionsBX;` to `using Compze.Internals.TransactionsBX;`.
  A project that uses them references Compze.Internals.TransactionsBX 0.78.0-alpha, unless it gets it through
  Compze.Tessaging or Compze.Teventive. `EnlistInAmbientTransactionUsageGuard` is no longer public: Compze.DocumentDb, its
  only user, keeps it.

## 0.77.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.76.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.75.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.74.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.73.0-alpha

- **Breaking.** `DurableResource` and `DurableResourcesOfTransactions` are gone. A database connection of Compze's and a memory
  image state store's files are still refused together in one transaction: .NET refuses a transaction's second durable
  participant.
- **Breaking.** `IThrowOnReentrancyAsyncLock`, `TransactionBX.NoTransactionEscalationScope` and
  `TransactionBX.AllowDistributedTransactions` are gone: only Compze.Sql used them, and it has them now. A Compze database
  connection refuses a distributed transaction's two-phase commit whatever the process allows.

## 0.72.0-alpha

- No changes of its own: every release publishes all of Compze's packages.

## 0.71.0-alpha

- **Breaking: removed `DateTimeBX.ToUniversalTimeSafely()`, which moved to Compze.SystemBX as `ToUniversalTimeRequiringKind()`.**
  It behaves the same: an `ArgumentException` when the time's `Kind` is Unspecified, otherwise `ToUniversalTime()`. Call
  `ToUniversalTimeRequiringKind()` in its place, with `using Compze.SystemBX;`.
- **Requires newer minor versions of other Compze packages:** Compze.SystemBX 0.7.0-beta (was 0.6.0-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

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

## 0.37.1-internal

- Uses Compze.Threading 0.30.0 and Compze.SystemBX 0.6.0-beta. System.Text.Json can now read the arrays it writes for
  `ImmutableValueEqualityList<T>`. Source-generated contexts must include the item type if it occurs only in those lists.
- **Requires newer minor versions of other Compze packages:** Compze.SystemBX 0.6.0-beta (was 0.5.0-beta), Compze.Threading 0.30.0 (was 0.29.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.37.0-internal

- **Breaking: renamed from Compze.Internals.SystemCE, and its bux classes are marked BX, not CE:** BX marks a bux, our word
  for beautifying, simplifying extensions for another library. Take the package Compze.Internals.SystemBX in place of
  Compze.Internals.SystemCE, and rename:
  - **The namespaces:** `Compze.Internals.SystemCE` is `Compze.Internals.SystemBX`, and each `CE` below it is `BX`:
    `CollectionsBX.GenericBX`, `DiagnosticsBX`, `IOBX`, `LinqBX`, `ReflectionBX`, `ThreadingBX`, `ThreadingBX.TasksBX` and
    `TransactionsBX`.
  - **The classes:** `AssemblyCE`, `CastCE`, `DateTimeCE`, `DirectoryCE`, `DirectoryInfoCE`, `EnumCE`, `EnumerableCE`,
    `FileSystemInfoCE`, `LinkedListCE`, `ObjectCE`, `PathCE`, `ReadOnlyDictionaryCE`, `ReadonlyCollectionsCE`, `StringCE`,
    `SyncOrAsyncCE`, `TaskCE`, `TimeSpanCE`, `TransactionCE` and `TypeCE` end in `BX`; `DisposableCECollections` is
    `DisposableBXCollections`, `TaskCEExceptionHandling` is `TaskBXExceptionHandling`, and `TransactionScopeCe` is
    `TransactionScopeBX`. `ObjectCE.ToStringCE` is `ObjectBX.ToStringBX`.
  - **`IAsyncLockCE` is `IAsyncLock`:** our own lock over `SemaphoreSlim`, not a bux, so it has no mark.
  An extension method called as one compiles unchanged once its namespace is renamed, but code compiled against
  0.36.1-internal must be rebuilt.
- **Built against Compze.SystemBX 0.5.0-beta, which was Compze.SystemCE 0.4.0-beta,** with Compze.Unit 0.8.0, whose `Unit`
  is in the root namespace `Compze`, Compze.Underscore 0.8.0 and the Threading family 0.29.0, released from
  [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Their changelogs say what else a consumer renames.

## 0.36.1-internal

- **`AsyncWorkBeforeCommit`:** work that a transaction's participants register to do asynchronously just before it commits.
  `TransactionScopeCe`'s asynchronous forms do it, after their own work and before they commit, when their scope began the
  transaction. Work that fails aborts the transaction, with a `TransactionAbortedException` whose inner exception is the failure.

## 0.36.0-internal

- Compze.Threading now releases independently of Compze.Threading.Interprocess. If you also use Interprocess, pair its 0.28.0-alpha release with Threading 0.28.0.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.28.0 (was 0.27.0-alpha), Compze.Underscore 0.7.0 (was 0.6.1-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.35.0-internal

- **An assertion that passes no longer builds anything of its failure message.** Those whose messages hold values built the
  message's closure on every call, also when the assertion passed; they now take Compze.Contracts 0.8.0's interpolated message,
  which is formatted only when the assertion fails. The exceptions and their messages are as before.
- **Requires newer minor versions of other Compze packages:** Compze.Contracts 0.8.0 (was 0.7.3). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.34.0-internal

- **Built against the Threading family 0.27.0-alpha and Compze.SystemCE 0.4.0-beta,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.SystemCE 0.4.0-beta (was 0.3.0-beta), Compze.Threading 0.27.0-alpha (was 0.26.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.33.0-internal

- **Breaking: `UncatchableExceptionsGatherer`, which gathered failures that a finalizer could not throw, is gone.** Nothing used it, in Compze or in the repositories that use Compze.
- **`DisposeAll` disposes every item even when disposing one of them throws,** then throws what they threw: a single failure as itself, and several as one `AggregateException` holding each, in the order they were thrown. It stopped at the first `Dispose` that threw, leaving the rest undisposed: when Compze.Tessaging's router, which disposes its connections with it, failed to dispose one, it left those after it open.
- **Requires newer minor versions of other Compze packages:** Compze.SystemCE 0.3.0-beta (was 0.2.0-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.32.0-internal

- **`IFailuresReportedOncePerRun`, which reports the failures of work done over and over once for each run of them,** with `using Compze.Internals.SystemCE;`: the first failure after a round that succeeded, each later failure that differs from the one reported before it, and the round that succeeds after them, rather than the same failure at every round, as a polling loop's log otherwise gets it every second. `IFailuresReportedOncePerRun.New(reportAFailure, reportTheRecovery)` makes one, the recovery's callback being optional; tell it of each round with `Report(failure)` or `ARoundSucceeded()`. Two failures are the same when they are of the same type, with the same message, so a failure whose message holds a time, an id or a count is reported at each round. Rounds may be reported from any thread, and the callbacks run outside its lock, so a callback may itself report a round. `IFailuresReportedOncePerRunForEach.New<TThing>(reportAFailure, reportTheRecovery, comparer)` does the same for each of several things, such as each file a look reads, with `Report(thing, failure)`, `ARoundSucceeded(thing)`, and `Forget(thing)` for a thing that is gone; it keeps a thing's run only while the run is under way.

## 0.31.0-internal

- **Breaking: `AppendInvariant` on a `StringBuilder` moved to Compze.SystemCE,** in its 0.2.0-beta, which this release requires, beside its new twin `AppendLineInvariant`: replace `using Compze.Internals.SystemCE.TextCE;` with `using Compze.SystemCE.TextCE;`. The calls stay as they are. Its handler, `StringBuilderCE.AppendInvariantHandler`, which no call names, is gone with it.
- **Breaking: `DateTimeCE.ParseInvariant(text)` is gone:** call `DateTime.ParseInvariant(text)`, with `using Compze.SystemCE;`, which Compze.SystemCE 0.2.0-beta has for every `IParsable<T>`, as it has `ToStringInvariant(format)` for every `IFormattable` and `Invariant($"…")` for an interpolated string.
- **Requires newer minor versions of other Compze packages:** Compze.SystemCE 0.2.0-beta (was 0.1.0-beta). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.30.0-internal

- **Breaking: `TaskCE.RunAsync`, `TaskCE.RunOnDedicatedThreadAsync` and `ThreadPoolCE.DescribeState()` moved to Compze.Threading,** as public API, in its 0.26.0-alpha, which this release requires: replace `TaskCE.RunAsync(` with `Task.RunOnThreadPoolAsync(` and `TaskCE.RunOnDedicatedThreadAsync(` with `Task.RunOnDedicatedThreadAsync(`, static members of `Task` with `using Compze.Threading.Tasks;`, and `ThreadPoolCE.DescribeState()` with `ThreadPool.DescribeState()`, with `using Compze.Threading;`. What changed on the way is in Compze.Threading's changelog, 0.26.0-alpha.
- **`ContinueWithAsync` now keeps its promise: the continuation never runs on the calling thread.** A thread-pool thread that called it on a finished task and at once waited synchronously for the task it returns ran the continuation itself, about 3 times in 4, by task inlining, as the BCL's `ContinueWith` does. The continuation now runs as a thread-pool work item of its own, and the task returned has no work of its own for a wait to run inline.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.26.0-alpha (was 0.24.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.29.0-internal

- **Breaking: the conveniences designed for every consumer moved to Compze.SystemCE,** a package with an API kept stable, released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), which this one now depends on. Their namespaces are this package's with `Compze.SystemCE` for `Compze.Internals.SystemCE`: the `*Ordinal` and `*OrdinalIgnoreCase` string methods, `ToLowerInvariantIntentional`, `Join`, `IntCE`, the `TimeSpan` factories `Milliseconds()`, `Seconds()`, `Minutes()`, `Hours()` and `Days()`, `FailureGatherer`, `Environment.PhysicalCoreCount`, `Disposable` and `ScopedChange` with `using Compze.SystemCE;`; `ImmutableValueEqualityList<T>`, `ToImmutableValueEqualityList()` and `DictionaryCE` with `using Compze.SystemCE.CollectionsCE.GenericCE;`; `CartesianProduct` with `using Compze.SystemCE.LinqCE;`; and `SimpleObservable<T>` and `Subscribe(onNext)` with `using Compze.SystemCE.ReactiveCE;`. Three moved further: `Through`, `Until` and `By` are in `IntCE`, with `using Compze.SystemCE;`, and `GetOrAddDefault` is `GetOrAddNewValue`. What changed on the way is in Compze.SystemCE's changelog, 0.1.0-beta. The rest stays here, Compze's own kitchen sink, whose API may change at any release.

## 0.28.0-internal

- **`FailureGatherer`, which runs steps one after another, each whatever the steps before it threw, and throws their failures once every step has run,** with `using Compze.Internals.SystemCE;`: nothing when none failed, a single failure as itself, with the stack trace of where it was thrown, and several as one `AggregateException` holding each, in the order they were thrown, whose message the caller gives, to say what was being done. Such as for a disposal that releases each of its resources even when releasing one of them fails. `FailureGatherer.RunEach(message, steps)` runs a list of `Action`s, and `RunEachAsync(message, steps)` a list of `Func<Task>`s, each step starting only once the one before it has ended. An instance serves steps that aren't one list known up front: `Run(step)` and `RunAsync(step)` run one, gather what it throws, and say whether it succeeded; `Add` gathers a failure no step threw, or several; `Count` says how many it has gathered; and `ThrowIfAny(message)` throws them. .NET's `Task.WhenAll` also keeps every failure, but runs its tasks at once, and an `await` of it throws only the first failure.

## 0.27.0-internal

- **Breaking: `ListWithValueEquality<T>` is renamed `ImmutableValueEqualityList<T>`,** its sname now saying that it never changes. With it, `ToListWithValueEquality()` is renamed `ToImmutableValueEqualityList()`, and the class of the `Create` method that collection expressions call, `ListWithValueEquality`, is renamed `ImmutableValueEqualityList`. Declare a member that is to have value equality as `ImmutableValueEqualityList<T>` itself, never as an `IReadOnlyList<T>` or another interface it implements, and never rely on its equality through one: an interface says nothing about equality, so nothing keeps a `List<T>`, which equals only itself, out of such a member, silently breaking the value equality of the class or record holding it.

## 0.26.0-internal

- **`ToLowerInvariantIntentional()`, on `string`,** with `using Compze.Internals.SystemCE;`: exactly what .NET's `ToLowerInvariant()` returns, for where lower case is the form the string is wanted in, such as configuration keys, heading anchors and file names. The .NET analyzers' rule CA1308, "Normalize strings to uppercase", warns at every `ToLowerInvariant()`, taking it to be a normalization for comparing; a call of this method says the lower case is wanted, with no suppression at the call, and the rule goes on catching lower-casing done to compare. To compare while ignoring case, use the `*OrdinalIgnoreCase` methods, such as `EqualsOrdinalIgnoreCase`, instead.

## 0.25.0-internal

- **`ListWithValueEquality<T>`, an immutable list that equals any other such list holding equal items in the same order,** with a hash code to match, with `using Compze.Internals.SystemCE.CollectionsCE.GenericCE;`. A class or a record with a member of this type has value equality with no `Equals` written by hand, which a member declared as an array, a `List<T>`, an `IReadOnlyList<T>` or an `ImmutableArray<T>` doesn't give it: each of those equals only itself. It implements `IReadOnlyList<T>` and `IEquatable<ListWithValueEquality<T>>`, its `==` and `!=` compare as its `Equals` does, and it compares items with `EqualityComparer<T>.Default`. Made with a collection expression, such as `ListWithValueEquality<string> tags = ["red", "green"]`, or from any sequence with `ToListWithValueEquality()`. It copies the items it is made from, so a change to the source afterwards changes nothing in it. Its hash code is computed as it is made: as with a dictionary's keys, an item's hash code must not change while the list holds it.

## 0.24.0-internal

- **`StartsWithOrdinal(char)`, `EndsWithOrdinal(char)` and `LastIndexOfOrdinal(char)`, on `string`,** with `using Compze.Internals.SystemCE;`: .NET's methods of those names with `StringComparison.Ordinal`. .NET 11 added `StartsWith`, `EndsWith` and `LastIndexOf` of a char with a `StringComparison`, so the analyzer now asks for one on the bare calls.
- **`IndexOfOrdinal(char, int startIndex)` and `IndexOfOrdinal(string, int startIndex)`, on `string`:** .NET's `IndexOf` of those with `StringComparison.Ordinal`, the search starting at `startIndex`.
- **Breaking: `GetHashcodeOrdinal` is renamed `GetHashCodeOrdinal`,** as .NET spells `GetHashCode`. A package built against the old name, such as Compze.DocumentDb 0.10.0-alpha and earlier, throws `MissingMethodException` beside this version: upgrade it with this one.
- **`LinkedListCE.AddBefore` and `LinkedListCE.Replace` name the argument that is null** in the `ArgumentNullException` they throw, which named none.
- **`TypeCE.Implements<T>()` of a `T` that is no interface says so:** it throws Compze.Contracts' `ArgumentAssertionFailedException`, an `ArgumentException`, naming the failed condition, where its `ArgumentException` held only the text `TImplemented`.

## 0.23.0-internal

- **Ordinal comparisons that ignore case, on `string`,** with `using Compze.Internals.SystemCE;`: `EqualsOrdinalIgnoreCase`, `ContainsOrdinalIgnoreCase`, `StartsWithOrdinalIgnoreCase` and `EndsWithOrdinalIgnoreCase`, each as .NET's method of that name with `StringComparison.OrdinalIgnoreCase`. `EqualsOrdinalIgnoreCase` takes a nullable string on both sides, as `string.Equals(a, b, StringComparison.OrdinalIgnoreCase)` does: two nulls are equal, a null and a string are not, and it may be called on a null.
- **`IndexOfOrdinal(string)`,** beside `IndexOfOrdinal(char)`: .NET's `IndexOf(string)` compares by the current culture's rules.
- **Each of the `*Ordinal` helpers on `string` has a doc comment,** which says how it compares.

## 0.22.0-internal

- **Built against the Threading family 0.24.0-alpha,** released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities). Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.24.0-alpha (was 0.20.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.21.1-internal

- **`TransactionScopeCe.ExecuteAsync(action, timeout)` rolls its transaction back at the timeout outside the `ExecutionContext` of the unit of work,** as .NET's own timeout does: the handlers of the transaction's completion, which that rollback runs, no longer find the aborted transaction ambient.

## 0.21.0-internal

- **`Environment.PhysicalCoreCount`,** with `using Compze.Internals.SystemCE;`: the number of physical processor cores the process can run on, counting each core once however many hardware threads it runs, as with hyperthreading, where .NET's `Environment.ProcessorCount` counts every hardware thread. Never more than `Environment.ProcessorCount`, which also counts a limit on the process's share of the processors, such as a container's. Read once from the operating system: on Windows, Linux and macOS. Elsewhere, or on a Linux without the processor topology under /sys, it is `Environment.ProcessorCount`.

## 0.20.1-internal

- **`TimeSpanCE.FormatReadable` keeps the minutes, hours and days of a time of a minute or more,** showing it in the layout of .NET's constant format, `[d.]hh:mm:ss`, with the fraction of a second as before: 61 seconds shows as `00:01:01.000_000_0`, where it showed as `01.000_000_0`. A shorter time shows as before.

## 0.20.0-internal

- **Built against the Threading family 0.20.0-alpha,** now released from [mlidbom/Compze.Utilities](https://github.com/mlidbom/Compze.Utilities), and with it Compze.Contracts 0.7.3, Compze.Unit 0.6.1-beta and Compze.Underscore 0.6.1-beta. Nothing a consumer of this package sees changed.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.20.0-alpha (was 0.17.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.19.1-internal

- **`TimeSpanCE.FormatReadable` shows a time under a millisecond in microseconds,** such as `500 microseconds`: it showed one of a microsecond or more in seconds, such as `00.000_500_0`. It writes the microseconds and nanoseconds in the invariant culture, as it writes the seconds.

## 0.19.0-internal

- **Breaking: `caf()` moves to Compze.Threading,** as its public API, in the namespace `Compze.Threading.Tasks`. Code that calls `caf()` needs `using Compze.Threading.Tasks;`, and `using Compze.Internals.SystemCE.ThreadingCE.TasksCE;` only for what else it uses of that namespace, such as `TaskCE`. Code compiled against an earlier version of this package must be compiled again.
- **`DurableResource` and `DurableResourcesOfTransactions` are public, in `Compze.Internals.SystemCE.TransactionsCE`:** the record of the durable resources that take part in each transaction, which refuses a resource that can't share its transaction with another, or is refused by one. Compze.Sql.Common's database connections and the files of Compze.Teventive.MemoryImageStateStore take part through it.
- **Grants its internals to no other package:** Compze.Sql.Common and Compze.Teventive.MemoryImageStateStore use only its public API now, so they no longer require this package's exact version, and a release of this package no longer releases them, nor the packages that require theirs.
- **No longer requires Compze.Threading's exact version:** it uses only Compze.Threading's public API now, so a release of Compze.Threading no longer releases this package, nor the packages that require this package's exact version.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.17.0-alpha (was 0.16.3-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.18.3-internal

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.16.3-alpha (was 0.16.2-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.2-internal

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.16.2-alpha (was 0.16.1-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.1-internal

- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.16.1-alpha (was 0.16.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.18.0-internal

- **Breaking:** All four `Locked` and `LockedAsync` overloads on both `IAsyncLockCE` and `IThrowOnReentrancyAsyncLock` now accept an optional cancellation token for acquisition. `IAsyncLockCE.AsyncLockCE` is internal. Create locks through the interface factories.
- A SQL operation can cancel its wait for exclusive use of its transaction's connection.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.16.0-alpha (was 0.15.0-alpha). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.17.0-internal

- **`TaskCE.RunOnDedicatedThreadAsync` refuses async work at compile time:** an async lambda, with a result or without, is a compile error saying to pass the blocking, synchronous part. Before, it bound as a function returning a `Task`, compiled without complaint, ran only the part before its first await on the dedicated thread, and returned a task that completed when that part did.
- **A transaction that a participant refuses to commit says why:** `TransactionScopeCe`'s `Execute` and `ExecuteAsync`, which Compze.DependencyInjection's `ExecuteUnitOfWork` and `ExecuteUnitOfWorkAsync` run a unit of work in, throw a `TransactionAbortedException` whose message gives the participant's reason, which stays its inner exception, where .NET's said only "The transaction has aborted.". And joining an ambient transaction at another isolation level than the unit of work's `ReadCommitted`, such as the `Serializable` that a `TransactionScope` begins by default, throws an `InvalidOperationException` that names both levels and says what to do, where .NET threw an `ArgumentException` that named neither.
- **`caf(ConfigureAwaitOptions)`, for a `Task`:** an await configured as the BCL's `Task.ConfigureAwait(ConfigureAwaitOptions)` configures one, such as by `SuppressThrowing`, by which a failed or canceled task ends the await without throwing, that resumes on the thread pool as `caf()` does. `ContinueOnCapturedContext`, which would contradict that, throws an `ArgumentException`.
- **Breaking: the awaitables that `caf()` returns move to Compze.Threading, in the namespace `Compze.Threading.Tasks`,** so that Compze.Threading's own awaits can use them. Code that calls `caf()` compiles as before. Code that names the type `caf()` returns needs `using Compze.Threading.Tasks;`, and code compiled against an earlier version of this package must be compiled again.
- **Breaking: `IAsyncShared<TShared>` and its factory `IAsyncShared` are removed,** as no code uses them any more. An `IAsyncLockCE` beside the shared object serializes the work on it the same way: `await asyncLock.LockedAsync(async () => …)`.
- **Breaking: `AssemblyBuilderCE` and `TypeBuilderCE` are removed,** reflection-emit helpers for a generator Compze no longer has. `AssemblyBuilder.DefineDynamicAssembly` and `TypeBuilder`'s own `DefineField`, `DefineProperty` and `DefineMethod` do what they did.
- **Breaking: `ThreadCE.JoinCE`, `Constructor.HasDefaultConstructor`, `EnumerableCE.ToReadOnlyList` and `ReadonlyCollectionsCE.RemoveFromCopy` are removed,** as no code used them. Instead: `if(!thread.Join(timeout)) throw …`; `type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes) != null`; `ToList()` or `ToArray()`, each an `IReadOnlyList<T>`; and `new Dictionary<TKey, TValue>(dictionary)` with `Remove(key)` on the copy.
- **Breaking: `ValidatableObjectCE.CreateValidationResult` is removed,** which made a `ValidationResult` from expressions such as `() => Password` naming the invalid members. Name them with `nameof` instead: `new ValidationResult(message, [nameof(Password)])`.
- **Requires exact versions of the Compze packages whose internals it uses:** Compze.Threading 0.15.0-alpha (was 0.14.1-alpha or newer). Upgrading to this version upgrades each package listed here to exactly that version, so their changelogs apply to this upgrade as well.

## 0.16.0-internal

- **Breaking: the code after an await through `caf()` runs on the thread pool, unless a thread-pool thread completed the awaited task,** where it goes on inline, as with `ConfigureAwait(false)`, and a task already completed goes on synchronously, as before. Until now `caf()` was `ConfigureAwait(false)`, and the code after the await ran on whichever thread completed the task: a thread of its own, such as one blocking work runs on, which may end meanwhile, and Windows cancels the I/O a thread began when it ends, so that a database read fails with a `SocketException` 995. Every `caf()` await of yours now resumes on the thread pool too. `caf()` returns `TaskAwaitableResumingOnTheThreadPool`, and siblings for `Task<TResult>`, `ValueTask`, `ValueTask<TResult>` and `IAsyncDisposable`, in place of the BCL's configured awaitables: code that names the type `caf()` returns, rather than awaiting it, changes that type. What it costs an await is in `ConfigureAwaitCE`'s documentation.
- **`TaskCE.RunOnDedicatedThreadAsync`'s task runs its continuations on the thread pool, however it is awaited,** so that the code after an await of it never runs on the dedicated thread, which ends once its work is done. And tasks that its work creates as attached children no longer attach to it, as its code meant: `Task.Run` denies them too.

## 0.15.0-internal

- **Breaking: `FileReplacement`, `IdsOfTheProcessesUsingAFile` and `ExtendedLengthPath` are removed from `Compze.Internals.SystemCE.IOCE`,** as machinery for needs too unusual for Compze, which none of its own code used: their one user, the tooling they came from, keeps them itself, as it keeps the readers that 0.12.0-internal removed. To put a file in another's place while readers have that one open, rename it with POSIX semantics, through `SetFileInformationByHandle` with `FileRenameInfoEx`.

## 0.14.0-internal

- **`TransactionScopeCe.DefaultTimeout`, the 45-second backstop every unit of work created there carries, and `TransactionScopeCe.ExecuteAsync(Func<Task> action, TimeSpan timeout, TransactionScopeOption option = Required)`, whose transaction times out after the timeout given instead:** for work that runs longer by design, or must end sooner. `TransactionManager.MaximumTimeout` silently shortens a longer one, as .NET does.
- **`TransactionScopeCe.ExecuteAsync(action, timeout)`'s timeout holds even where .NET 11.0.0 loses a transaction's own,** as it can when threads start transactions with new timeouts at the same moment ([dotnet/runtime#136986](https://github.com/dotnet/runtime/issues/136986)): a timer of its own rolls the transaction back at its timeout, with a `TimeoutException` as the cause, as .NET's would. `DefaultTimeout`, on the other units of work, is still .NET's timeout alone.

## 0.13.0-internal

- **`IThrowOnReentrancyAsyncLock`: a lock held across awaits that throws at once when it is taken from inside its own hold,** by a nested use on the flow that holds it, or by work started inside the hold while the hold lasts, where `IAsyncLockCE` lets both in. It's for what only one may use at a time, such as a database connection, which children that a holder of `IAsyncLockCE` starts and awaits together would use at once. Its `IsHeldOnThisFlow` says whether taking it would throw.

## 0.12.1-internal

- **`IAsyncLockCE` let work started while it was held enter it later, while another flow held it.** Such work, a task say, inherits the holder's flow, and the lock counted a flow's entrances in it, so the work found itself counted in and entered without waiting, even after the hold had ended. A lock meant to keep two flows apart let them in at once. The work may still enter while the hold lasts, and the lock stays held until it leaves too; once the hold has ended, it takes its turn as any other flow does.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.14.0-alpha (was 0.13.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.12.0-internal

- **Breaking: `FileReadLettingItBeReplaced`, `LinesFromTheEnd` and `LinesWrittenAfterAPoint` are removed from `Compze.Internals.SystemCE.IOCE`,** as readers for needs too unusual for Compze: their one user, the tooling they came from, keeps them itself. A reader that lets a file be replaced while it reads opens it as `new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)`. `FileReplacement` and `IdsOfTheProcessesUsingAFile` stay.

## 0.11.0-internal

- **`FileReplacement.PutInPlaceUnlessThereIsOne(file, by)` writes a file once,** such as a claim that the first of several writers makes: it puts a file in place as `Replace` does, unless there is a file there, and returns false then, leaving both files as they are. Of several writers that put their files in the place at once, one finds none. Outside Windows, `File.Move` without overwriting can't promise that: it looks for a file and then renames, so two writers may both find none. Here the file is linked in place, which fails when there is one.
- **When Windows refuses a file because another process has it open, `FileReplacement`'s failure names who uses each file involved,** each process by its program's name and its id, such as `Windows counts as using it: MsMpEng (PID 4711)`.
- **`FileReplacement.Replace`'s documentation named the wrong exception:** a reader of the file that doesn't let it be deleted makes it throw an `IOException`, for Windows' sharing violation, not an `UnauthorizedAccessException`.
- **`IdsOfTheProcessesUsingAFile.Of(path)` gives the ids of the processes Windows counts as using a file or folder:** those that have it open, as a folder their current directory included, or mapped into their memory, as a program's file is. Windows only.

## 0.10.0-internal

- **Breaking: renamed for Microsoft.VisualStudio.Threading.Analyzers' VSTHRD200,** which asks a method that returns a task to end in Async, and one that doesn't not to: `TaskCE.Run` is `TaskCE.RunAsync`, `TaskCE.RunOnDedicatedThread` is `TaskCE.RunOnDedicatedThreadAsync`, `ContinueWithCE` is `ContinueWithAsync`, `WithAggregateExceptions` is `WithAggregateExceptionsAsync`, and `SyncOrAsyncCE.AsAsync`, which returns a function, is `ToCompletedTaskFunc`.
- **Breaking: `IAsyncLockCE` and `IAsyncShared<TShared>` are no longer `IDisposable`,** as nothing they hold needs disposing: their `SemaphoreSlim` allocates only a wait handle that they never ask for. Disposing one that was held, or waited for, broke its holder's release of it and its waiters, so code that owns one no longer disposes it. Code that did drops its `using` or `Dispose()`.
- **Breaking: `LazyCE<TValue>` moves to Compze.Threading,** in the namespace `Compze.Threading`, unchanged, so that applications can use it from a package meant to be referenced. Code that used it from here adds `using Compze.Threading;`. Compze.Threading is already a dependency of this package.
- **Files that other processes have open meanwhile, in `Compze.Internals.SystemCE.IOCE`:**
  - `FileReplacement.Replace(file, by)` puts a file written beside another in that one's place in one step, so that a reader finds the old file or the new one whole. On Windows it renames with POSIX semantics, which succeeds while readers have the old file open, where `File.Move` fails with "Access to the path is denied"; elsewhere it is `File.Move`, whose rename already does so.
  - `FileReadLettingItBeReplaced` reads a file letting others write, replace or delete it meanwhile, which `File.ReadAllText`, `File.ReadLines` and `File.OpenRead` don't: `AllText`, `Lines` and `Open`.
  - `LinesFromTheEnd` gives the complete lines of a file appended to a line at a time, such as a log, from the last one backwards, reading the file a chunk at a time from its end.
  - `LinesWrittenAfterAPoint` reads the complete lines written after a point in such a file, as UTF-8 bytes in a buffer of its own, and says where the next reading starts; reading on later reads the lines appended since.
  - `ExtendedLengthPath.Of(path)` gives a path as Windows' own file functions take it at any length, `\\?\` and the full path, for code that calls them directly. Windows only.
  For both line readers a line ends in LF or CRLF, and a byte order mark at the start of the file isn't part of its first line.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.13.0-alpha (was 0.12.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.9.0-internal

- **Internal support for keeping a memory image state store's files and a database connection out of one transaction; nothing public changes:** a record of the durable resources taking part in each transaction, through which a resource that can't share its transaction with another refuses it. The new versions of Compze.Sql.Common and Compze.Teventive.MemoryImageStateStore require this one.

## 0.8.0-internal

- **Targets .NET 11 (`net11.0`) instead of .NET 10, and is compiled with runtime async:** the runtime, instead of state machines the compiler generates, suspends and resumes its async methods, so live stack traces show the real call chain. An application that uses this version must target .NET 11.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.12.0-alpha (was 0.11.0-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.7.0-internal

- `ThreadPoolCE.DescribeState()`: the thread pool's state in one line, for the message of a wait that timed out, where the question is whether the pool starved. It replaces two descriptions of the same thing, in Compze.Tessaging's named-pipe connection pool and in the test infrastructure, and Compze.Threading.Testing's gates use it in their timeouts.
- **Requires newer minor versions of other Compze packages:** Compze.Threading 0.11.0-alpha (was 0.10.1-alpha). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.

## 0.6.2-internal

- Fixed: `StringCE.RemoveLinesWhere` and `StringIndenter.IndentToDepth` split a string at every line ending, LF and CRLF alike, and end the lines they return in `Environment.NewLine`. They split only at `Environment.NewLine`, so on Windows, text from a raw string literal in a package compiled on Linux, whose lines end in LF, was one line to them: Compze.Must's failure messages showed the placeholder for a line to leave out, `RemoveLine`, and Compze.Internals.Logging's exception messages, which indent with `IndentToDepth`, indented only their first line of such text.

## 0.6.1-internal

- `SimpleObservable` takes no lock: subscribing and disposing a subscription swap in a new immutable array of subscribers, trying again when another thread swapped in one of its own first. An observable nobody has subscribed to is one 24-byte object instead of 416 bytes, its own `IMonitor` included, which matters to code that gives each of a great many objects one, such as every `Taggregate`. Notifying the subscribers no longer allocates.

## 0.6.0-internal

- **`TaskCE.RunOnDedicatedThread`: blocking work an async caller awaits runs on a thread of its own.** For a wait on a synchronization primitive with no async form, which `TaskCE.Run` would park on a thread-pool thread. The pool keeps about one thread per processor and adds more slowly, so each parked pool thread leaves one fewer for every async continuation in the process; a few parked at once, and continuations wait seconds for a thread.

## 0.5.0-internal

- `LazyCE`: a factory that reads the value it is creating, directly or through another `LazyCE`, makes the read throw an `InvalidOperationException`, as `Lazy<T>` does. The lock lets the thread holding it enter again, so the factory ran again and again until the stack overflowed, which ends the process. Reading the value for the first time while holding a lock on the instance from outside, which the documentation forbids, throws the same exception.

## 0.4.2-internal

- `LazyCE` is cheap enough to create in large numbers: an instance is one 32-byte object instead of ten allocations and 424 bytes, and creating one and reading it once takes about 14 ns instead of 55. It no longer allocates an `IMonitor` of its own, but locks on itself, and only while the value is still being created. It still runs its factory once when threads read the value for the first time at the same moment. A thread that waits longer than `LockTimeout.Default` for another thread's factory now throws a `TimeoutException`, without the blocking thread's stack trace that `TakeLockTimeoutException` carried. `LazyCE` is sealed, since it is its own lock, and documented: don't lock on an instance from outside.

## 0.4.1-internal

- Fixed `SimpleObservable` calling its subscribers while holding its lock. Subscribing from inside a notification threw "Collection was modified", and a thread subscribing or disposing a subscription waited for every subscriber of an in-progress notification on another thread to finish — up to the lock timeout, then threw. The subscribers are now an immutable list that subscribing and disposing replace (copy-on-write), and `OnNext` notifies the list that was current when it was called, with no lock held. So a subscription disposed during a notification may still receive that notification, and notifications published from different threads are no longer serialized — as with Rx's `Subject<T>`, that is the publisher's job.
- Fixed `SimpleObservable` collapsing repeated subscriptions of the same observer into one: disposing either subscription silently ended both. Each subscription is now independent, and subscribers are notified in the order they subscribed.

## 0.4.0-internal

- `TransactionScopeCe.ExecuteAsync` is public and gains a result form: a transaction scope with async flow enabled around awaited work — the core of the async unit-of-work envelope.
- `TaskCE.Run(Func<Task>)`: starts async work on a thread-pool thread — guaranteed not inline on the caller — returning a task that completes when the whole async work does, not when its synchronous prefix returns.
- **`SingleThreadUseGuard` and `MultiThreadedUseException` are deleted.** Thread identity stopped being an invariant of correct executions: an async unit of work legitimately migrates across pool threads, with its transaction — which flows across awaits — as its identity. The misuse that fails loud is one component serving two transactions: `SingleTransactionUsageGuard` remains, and `ComponentUsedByMultipleTransactionsException` goes public as the surface consumers now meet. Knowingly lost: loud detection of a component shared across genuinely parallel transactionless work — the thread-era proxy has no async-era equivalent short of enter/exit bracketing.
- `Transaction.OnCompletedWithoutCommitting(action)` (`TransactionsCE`): runs the action when the transaction completes any way but a successful commit — the mirror of `OnCommittedSuccessfully`, so registering with both covers every outcome exactly once. What lets a reservation taken inside a transaction be released exactly when the transaction fails to commit (Compze.Tessaging's best-effort queue bound). `TransactionCE` also converted to the extension-block syntax.
- **The prune**: the utilities nothing in the solution calls are deleted, `CollectionCE` among them, and `UsageGuard` goes with the thread-affinity guarding above.
- `IAsyncShared` and `IAsyncShared<TShared>`: the async counterparts of the shared-state containers. `ThreadCE` joins the public surface.
- The visibility sweep reaches this package: non-public machinery moves below `_internal`/`_private` namespace sections — the markers that replaced the old `Internal`/`Private` spelling — and types and members are narrowed to the least visibility that compiles.

## 0.3.0-internal

- `ProcessIdentity` (`DiagnosticsCE`): identifies a specific OS process well enough that any process on the machine can ask whether it is still running — the process id plus its start time (the disambiguator that detects process id reuse), with cross-OS-tolerant start-time equality (on Unix a process's start time is reconstructed from a per-reader boot-time estimate, so exact tick equality is a Windows-only luxury). What the same-machine endpoint registry records for each announcing process.
- `IBinaryFile` is `IDisposable`: a binary file abstraction whose implementation holds an OS handle must be disposable — disposing an `IInterprocessObject` now releases its backing file's memory mapping through this.
- Added `SetInCopy` to the read-only-dictionary copy helpers: like `AddToCopy` but overwrites when the key is already present.
- Fixed `Constructor.GenericTypeConstructor`: its compiled-constructor cache was shared across all instances and keyed only by the argument type, so closing two different generic type definitions over the same argument type handed the second caller the first one's constructor. Concretely: a `DogTaggregate` inheriting `AnimalTaggregate` published its tevents wrapped in the `CatTevent<>` wrapper if a cat had published first.

## 0.2.1-internal

- Refactoring.

## 0.2.1-alpha

- Refactoring.

## 0.2.0-alpha.1

Refactoring.

## 0.1.0-alpha.3

- Initial pre-release
