# Splitting SystemCE: what moves to a stable Compze.SystemCE, and what stays

Topic `088d0298ff9c4bf8853aa10467c27cac`. Magnus decided the split on 2026-12-10: what consumers can rely on moves into a
new, stable release family, `Compze.SystemCE`, in the Compze.Utilities fproj; `Compze.Internals.SystemCE` stays in
Compze as the internal kitchen sink, and may depend on the stable family. This document is step 1, the inventory, for his
call. Magnus approved it on 2026-12-10 ("go"); what was built is under [As built](#as-built), at the end.

**Recommended: 12 of `Compze.Internals.SystemCE`'s 72 public types move whole, and parts of 4 more: the string helpers,
the TimeSpan factories, `ImmutableValueEqualityList<T>`, `FailureGatherer` and a few more. The rest stays.** A type
moves only when all three hold:

- **It is stable:** its shape has settled, with no open review of its design.
- **It is designed for every consumer** (`.claude/rules/02-universal-compze/01-strategy/012-public-types-are-designed-for-every-consumer.md`):
  no trap or gap that only Compze's own way of calling it avoids.
- **It improves on the BCL,** if only by reading better (`001-compze-has-only-what-improves-on-the-bcl.md`).

Whether a consumer uses a type today doesn't decide it. It tells which of the stayers to look at again.

## What moves

The column *Outside Compze* counts uses in Royder, Deskmancer, JAStudio, the tooling (`~/.claude/src`) and
Compze.Utilities, in the files that import a SystemCE namespace. It is a rough count by regex, so a namesake from another
library in the same file counts too.

| Type, in `Compze.Internals.SystemCE…` | Members | Why it moves | Outside Compze | Depends on, and what to settle in the move |
|---|---|---|---|---|
| `StringCE` (part) | the 17 `*Ordinal` methods: `ContainsOrdinal`, `StartsWithOrdinal`, `IndexOfOrdinal`, `ReplaceOrdinal`, `GetHashCodeOrdinal`… | Reads better than passing `StringComparison.Ordinal`, and the analyzer asks for one at every bare call. The rule's own example. | Royder 166, Deskmancer 23, JAStudio 197 | Nothing. |
| `StringCE` (part) | `EqualsOrdinalIgnoreCase`, `ContainsOrdinalIgnoreCase`, `StartsWithOrdinalIgnoreCase`, `EndsWithOrdinalIgnoreCase` | As above, with `StringComparison.OrdinalIgnoreCase`. | Royder 20, Deskmancer 26, JAStudio 27 | Nothing. |
| `StringCE` (part) | `ToLowerInvariantIntentional` | Says the lower case is the form wanted, so CA1308 needs no suppression at the call and still catches lower-casing done to compare. | Deskmancer 3, JAStudio 11, tooling 17 | Nothing. Its sname is marked `review-naming:` already. |
| `StringCE` (part) | `Join()`, `Join(separator)` on `IEnumerable<string>` | Ends a fluent chain where `string.Join` has to wrap it. | Royder 11, Deskmancer 14, JAStudio 19, tooling 4 | Nothing. |
| `IntCE` | `ParseInvariant`, `ToStringInvariant` | Reads better than passing `CultureInfo.InvariantCulture`, which CA1305 asks for at each call. | Deskmancer 11 | Nothing. |
| `TimeSpanCE` (part) | `Milliseconds`, `Seconds`, `Minutes`, `Hours`, `Days`, on `int`, `long` and `double` | `5.Seconds()` reads better than `TimeSpan.FromSeconds(5)`. | Deskmancer 1 | Nothing. The rest of `TimeSpanCE` stays (below). |
| `ImmutableValueEqualityList<T>`, with its builder `ImmutableValueEqualityList` and `ToImmutableValueEqualityList()` | all | Gives a record or class value equality with no hand-written `Equals`; nothing in the BCL does. Renamed in 0.27.0-internal to say it never changes; nothing open on it since. | Deskmancer 3 | Nothing. `ToImmutableValueEqualityList()` sits today in `CollectionsCE.GenericCE.EnumerableCE` beside `OfTypes`, which stays: it moves alone. |
| `FailureGatherer` | all | Runs every step of a teardown and throws all their failures; `Task.WhenAll` runs its tasks at once and an await throws only the first. | tooling 5 | Its awaits use Compze.Threading's `caf()`: the move writes `ConfigureAwait(false)` instead, so the family needs no Threading. The newest type here (0.28.0-internal); its snames are marked `review-naming:`. |
| `DictionaryCE` | `GetOrAdd(key, Func<TValue>)`, `GetOrAddDefault(key)` on `IDictionary<,>` | The BCL has `GetOrAdd` only on `ConcurrentDictionary`. | JAStudio 5 or more, Utilities 1 | Compze.Contracts' `Argument`. |
| `LinqCE.EnumerableCE` (part), with `EnumerableCE.IterationSpecification` | `Through`, `Until`, `By` | `1.Through(5)` and `0.Until(count)` say their bounds, where `Enumerable.Range`'s second argument is a count. | tooling 12 | Nothing. The move fixes a bug: `Through(int.MaxValue)` never ends, as `me++` wraps to `int.MinValue`. |
| `LinqCE.CartesianProductGenerator` | `CartesianProduct` | The BCL has none. xUnitMatrix keeps a copy of it. | Utilities 1 (the copy) | Nothing. |
| `EnvironmentCE` | `Environment.PhysicalCoreCount` | `Environment.ProcessorCount` counts hardware threads; the BCL has no count of cores. On Windows, Linux and macOS. | none | Its `_private` `PhysicalProcessorCores` moves with it; the family's sproj needs `AllowUnsafeBlocks`. |
| `ReactiveCE.SimpleObservable<T>` and `ReactiveCE.ObservableCE` | `OnNext`, `Subscribe`, `Subscribe(Action<T>)` | The BCL has `IObservable<T>` and no implementation of it. Lock-free, its semantics documented. | JAStudio 6, Deskmancer 1 | `Disposable` (moves), its `_private` `SimpleObserver` (moves along), Contracts' `Argument`. The move renames its type parameter `TTevent` to `T`: a tevent is Compze's term, not every consumer's. `Subscribe(Action<T>)` is ambiguous beside System.Reactive's in a file that imports both. |
| `Disposable` | the constructor taking the `Action` to run, once, at `Dispose` | The BCL has no disposable from an action. | none | Contracts' `Argument`. A consumer that imports System.Reactive.Disposables too gets an ambiguous `Disposable`. |
| `ScopedChange` | `Enter(onEnter, onDispose)` | A change undone at `Dispose`, in one line instead of a try/finally. | none | `Disposable`. |

**The family depends on Compze.Contracts alone,** which is in Compze.Utilities already. No type that moves depends on one
that stays. Among those that stay, many use the movers, such as `StringIndenter` using `Join`: that is the allowed
direction, `Compze.Internals.SystemCE` taking `Compze.SystemCE` as a package.

**Namespaces:** each type keeps its place below the root, and the root `Compze.Internals.SystemCE` becomes
`Compze.SystemCE`: `Compze.SystemCE`, `Compze.SystemCE.CollectionsCE.GenericCE`, `Compze.SystemCE.LinqCE`,
`Compze.SystemCE.ReactiveCE`. A consumer's file that uses only the movers changes its usings and nothing else.
`Compze.SystemCE` is already the namespace of Compze.Unit's `Unit`, `UnitStatics` and `UnitConvert`, also in Compze.Utilities;
two packages sharing a namespace is ordinary in .NET.

## What stays in Compze.Internals.SystemCE

### It belongs in Compze.Threading, a question of its own

Moved since, on topic `76a3b652d48346dbbb2ccce20c2ca054`: Compze.Threading 0.26.0-alpha has `Task.RunOnThreadPoolAsync`, `Task.RunOnDedicatedThreadAsync`
and `ThreadPool.DescribeState()`. `ContinueWithAsync` stays out of Compze.Threading; whether Compze.Internals.SystemCE keeps it is open on that topic.

| Type | Why it stays |
|---|---|
| `ThreadingCE.TasksCE.TaskCE`: `RunAsync`, `RunOnDedicatedThreadAsync`, `ContinueWithAsync` | Running work on threads is Compze.Threading's concept, not a convenience over the BCL. Compze.Threading.Testing and DbPool keep copies, and its own `refactor:` comment waits for Compze.Threading to offer it. JAStudio (15) and the tooling (20) use it, so moving it to Compze.Threading is put to Magnus separately. |
| `ThreadingCE.ThreadPoolCE` (`DescribeState`) | The same: Compze.Threading.Testing keeps a copy. |
| `ThreadingCE.Async.IAsyncLockCE`, `IThrowOnReentrancyAsyncLock`, `AsyncLockTimeoutException` | Locks held across awaits, which Compze.Threading leaves out on purpose (the locking rule). Compze's own. |

### Compze's own machinery

| Type | Why it stays |
|---|---|
| `TransactionsCE`: `DurableResource`, `DurableResourcesOfTransactions`, `EnlistInAmbientTransactionUsageGuard`, `TransactionCE`, `TransactionScopeCe`, `VolatileTransactionParticipant`, `VolatileLambdaTransactionParticipant`, `Testing.TransactionInterceptorExtensions` | System.Transactions plumbing for Compze's persistence, still changing with it. The tooling uses `TransactionScopeCe` (3). |
| `UsageGuards`: `IUsageGuard`, `UsageGuard<T>`, `CombinationUsageGuard`, `SingleTransactionUsageGuard`, `ComponentUsedByMultipleTransactionsException` | Compze's guard of components against use from several transactions. |
| `ReflectionCE.Constructor` with `For<T>`, `DefaultConstructor`, `WithArguments<T>`, `GenericTypeConstructor`, `Compile`, `ConstructorCompiler<T>` | Compiled constructors for Compze's serializer and container. |
| `ReflectionCE.TypeCE`, `TypeMethods`, `TypeTExtensions`, `Type<T>` with `TypeOperators` | Reflection for Compze's type routing and Must's messages; changed as recently as 0.24.0-internal. `Is<T>` on a `Type` reads ambiguously for a consumer. |
| `ReflectionCE.AssemblyCE` | `SimpleName` and `PublicKeyTokenString`: small gain over `GetName()`, shaped for Compze's checks. |
| `IStaticInstancePropertySingleton<T>` | Meant for Compze's serializer. |
| `CompzeEnvironment` | Whether Compze's CI runs it. |
| `UncatchableExceptionsGatherer` | For Compze's tests; nothing uses it. |
| `ThreadingCE.TasksCE.TaskCEExceptionHandling`, `ThreadingCE.SyncOrAsyncCE` | Compze's own adapters. |
| `ThreadingCE.TasksCE.TaskCE`: `ResultUnwrappingException`, `WaitUnwrappingException` | Compze's bridges from synchronous code to async, each caller marked `todo:urgent`. JAStudio uses one (1). |
| `ReentrancyGuard` | Not thread-safe; one use in Compze. |
| `DiagnosticsCE.ProcessIdentity` | Its equality tolerates a second of start-time skew, so it isn't transitive, and it catches only `InvalidOperationException` when reading a process's `StartTime`: shaped for Compze's endpoint registry, which only ever looks at the same user's processes. JAStudio uses it (2); the tooling has a `ProcessIdentity` of its own. |
| `DateTimeCE` | Carries an open `todo:review` on how Compze handles time zones; `TruncateToMicroseconds` is for Compze's SQL layers. |

### Not designed for every consumer, or not settled

| Type or members | Why it stays |
|---|---|
| `LinqCE.EnumerableCE.ForEach` | Runs the action over the sequence, then returns that same sequence, so a lazy source runs again when the result is used. Deskmancer uses it (about 3). |
| `LinqCE.EnumerableCE.None` | Has `None()` on lists and arrays and `None(condition)`, but no `None()` on `IEnumerable<T>`: a gap. |
| `LinqCE.EnumerableCE.Flatten<T, TChild>` | Its type arguments can't be inferred, so every call names both. |
| `TimeSpanCE`: `Min`, `Max`, `Sum`, `Average` of `IEnumerable<TimeSpan>` | Go through `TotalMilliseconds` as a `double`, so `Min` may return a value no item had. Could move once they work in ticks. |
| `TimeSpanCE.Nanoseconds` | Throws below 500 nanoseconds. |
| `TimeSpanCE.FormatReadable`, `TimeSpanCE.None` | Compze's output format; `None` for "zero or negative" says less than the truth. |
| `StringIndenter` | Indents by three spaces, Compze's house style. |
| `StringCE.RemoveLinesWhere`, `StringCE.Pluralize` | Line handling shaped for Compze's messages; English plurals by adding "s". |
| `CollectionsCE.GenericCE.LinkedListCE`, `ReadonlyCollectionsCE`, `ReadOnlyDictionaryCE` | Narrow, a few uses in Compze. `AddToCopy` returns a mutable `Dictionary` from a read-only one, where the BCL's `ImmutableDictionary.Add` does the job. |
| `DisposableCECollections.DisposeAll` | Stops at the first `Dispose` that throws, leaving the rest undisposed: it should gather the failures with `FailureGatherer`. |
| `ObjectCE.ToStringNotNull`, `CastCE.CastTo` | Compze's convention of asserting non-null; a cast does the rest. |
| `LinqCE.ExpressionUtil` | Nothing calls it; Must keeps a copy of its own. |

### The BCL does it as well: to remove, with Magnus's word

For `dev_docs/TODO/go-through-compze-for-what-the-bcl-does-as-well.md`.

| Type or members | What the BCL has |
|---|---|
| `EnumCE.IsValid` | `Enum.IsDefined<TEnum>(value)`, .NET 5. Nothing uses it. |
| `LinqCE.EnumerableCE.ChopIntoSizesOf` | `Enumerable.Chunk`, .NET 6. |
| `TimeSpanCE.MultiplyBy`, `DivideBy` | `TimeSpan`'s `*` and `/` operators with a `double`, .NET Core 2.0. |
| `StringCE.IsNullEmptyOrWhiteSpace` | `string.IsNullOrWhiteSpace`. Nothing uses it. |
| `ObjectCE.Repeat`, `ObjectCE.ToStringCE` | `Enumerable.Repeat`; `ToString() ?? ""`. `ToStringCE` is unused. |
| `EnumerableCE.OfTypes`, twice: in `LinqCE` and in `CollectionsCE.GenericCE`; `LinqCE.EnumerableCE.Create` | Collection expressions, `[typeof(A), typeof(B)]`, C# 12. The two `OfTypes` are the same code in two classes. |
| `IOCE`: `DirectoryCE` with `StandardDirectories`, `FileSystemInfoCE`, `DirectoryInfoCE`, `IBinaryFile`, `PathCE` | `DirectoryInfo` and `Path`. None of it is used anywhere. |

## What each consumer still takes from Compze.Internals.SystemCE after the move

- **Royder:** nothing. It uses only the ordinal helpers and `Join`, so it can drop the package.
- **Deskmancer:** `ForEach`. Its `AppendInvariant` moved to Compze.SystemCE 0.2.0-beta: see [As built](#as-built).
- **JAStudio:** `TaskCE.RunAsync` and `RunOnDedicatedThreadAsync`, `ProcessIdentity`, `WaitUnwrappingException`, and probably
  `ForEach`.
- **The tooling:** `TaskCE.RunOnDedicatedThreadAsync`, and `TransactionScopeCe`.

If `TaskCE` moves to Compze.Threading, JAStudio and the tooling keep only a handful of uses each.

## Later, once the family exists

Compze.Utilities' Must, xUnitMatrix and Threading.Testing keep private copies of SystemCE helpers, made when they moved
there (`dev_docs/moving-in-from-compze.md` in Compze.Utilities). Must's `StringCE` copy is mostly the ordinal helpers, and
xUnitMatrix's is `CartesianProduct`. Whether they take the new family instead is a question of their own dependencies, for
after this release.

## As built

- **Compze.SystemCE 0.1.0-beta,** a release family of its own in Compze.Utilities (branch `systemce-split` there). Beta: most
  of it is years old and settled, while `FailureGatherer` is days old and some snames are marked `review-naming:`.
- **The move changed a few things on the way,** each in the package's CHANGELOG.md:
  - `Through`, `Until` and `By` are in `IntCE`, with the other conveniences on `int`, so `using Compze.SystemCE;` brings them.
    Their class in `LinqCE` would have shared the sname `EnumerableCE` with Compze.Internals.SystemCE's, and been ambiguous
    wherever both namespaces are imported.
  - `Through` and `Until` end at the ends of `int`, counting in a `long`; `By(0)` throws.
  - `GetOrAddDefault` is `GetOrAddNewValue`: it adds `new TValue()`, never `default`. CA1711 refuses an sname ending in `New`.
  - `SimpleObservable<T>` and `Disposable` are sealed, and `SimpleObservable`'s type parameter is `T`, not `TTevent`.
  - `FailureGatherer` awaits with `ConfigureAwait(false)`, marked `review:` at each await: the family stays below
    Compze.Threading, where `caf()` is, so that every library may use it.
- **`AppendInvariant` moved after all, in Compze.SystemCE 0.2.0-beta,** once listed above as what the BCL does as well: Magnus's go on
  its twin `AppendLineInvariant` (topic `278140ebcece48f9acffd8927a9da485`, 2026-12-10), whose wish set it beside the BCL's
  `AppendLine(CultureInfo.InvariantCulture, …)`, overrules that. Both are in `Compze.SystemCE.TextCE`, with `Invariant($"…")`,
  `ToStringInvariant(format)` on every `IFormattable` and `T.ParseInvariant(text)` on every `IParsable<T>`, which replace `IntCE`'s
  pair and `DateTimeCE.ParseInvariant`.
- **In Compze:** Compze.Internals.SystemCE depends on Compze.SystemCE. Compze.TypeIdentifiers maps Compze.SystemCE's
  `ImmutableValueEqualityList<T>` by the GUID it had, so stored data reads back as before.
- **The rules** that named Compze.Internals.SystemCE as the home of small conveniences name both packages, in Compze and in
  Compze.Utilities.
