# Compze.Internals.SystemCE — Public vs Internal Review

Review of all types in `Compze.Internals.SystemCE` to determine whether each is a good fit for a published NuGet package or should be moved to `Compze.Internals.SystemCE.Core`.

**Guiding criteria:**
- **Publish**: Genuinely useful general-purpose utility that users of the framework would benefit from. Stable API surface. Clear, unsurprising semantics.
- **Internal**: Framework implementation detail, quirky/opinionated API, unstable design, only useful inside Compze, or couples to internal infrastructure.

---

## Root Types

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `ActionBX` | internal | **Internal** ✓ | Already internal. Trivial `InvokeAll` helper + `NullOp` field. Pure implementation convenience. |
| `AsyncDisposable` | internal | **Internal** ✓ | Already internal. Mirror of `Disposable` for async. |
| `CastBX` | public | **Internal** | Single method `CastTo<T>`. Very opinionated fluent cast — not something external users need from a framework package. |
| `CompzeEnvironment` | public | **Internal** | Only checks `GITHUB_ACTIONS` env var. Pure internal CI concern. |
| `DateTimeBX` | public | **Publish** | `ToUniversalTimeRequiringKind`, `ParseInvariant`, `TruncateToMicroseconds` — all genuinely useful, well-documented, and general-purpose. |
| `Disposable` | public | **Publish** | Action-based `IDisposable` with thread-safe one-shot semantics. Classic utility pattern. Well implemented. |
| `DisposableBXCollections` | public | **Internal** | Single trivial `DisposeAll` extension. Not substantial enough for public API. |
| `EnumBX` | public | **Publish** | `IsValid<TEnum>()` with cached values. Useful, clean, general-purpose. |
| `GCCE` | internal | **Internal** ✓ | Already internal. Forces full GC — testing/diagnostic only. |
| `IntBX` | public | **Internal** | `ParseInvariant` / `ToStringInvariant` — two trivial one-liners wrapping `CultureInfo.InvariantCulture`. Barely substantial enough for a public type. |
| `IStaticInstancePropertySingleton<T>` | public | **Publish** | Well-defined interface with `static abstract`. Used by the serializer optimization path. Clear contract. |
| `LazyBX<T>` | public | **Internal** | Custom `Lazy<T>` replacement with `Reset()` and `ValueIfInitialized()`. Uses internal `IMonitor`. Opinionated alternative to BCL `Lazy<T>` — not obviously better for external users and couples to internal threading primitives. |
| `ObjectBX` | public | **Internal** | `ToStringBX`, `Repeat`, `ToStringNotNull` — grab-bag of tiny extensions on `object`. Not cohesive or substantial. |
| `ReentrancyGuard` | public | **Internal** | Niche utility for re-entrancy detection. Mutable state, `GetAndClearReentryWasAttempted` is a side-effectful getter. Internal implementation detail. |
| `ScopedChange` | public | **Publish** | Clean, well-documented pattern for temporary state changes with rollback. General-purpose. |
| `StringBX` (main) | public | **Publish** | `Join`, `IsNullEmptyOrWhiteSpace`, `Pluralize`, `RemoveLinesWhere` — useful string utilities. |
| `StringBX` (Ordinal) | public | **Publish** | `ContainsOrdinal`, `StartsWithOrdinal`, `ReplaceOrdinal`, `FormatInvariant`, `Invariant` — ordinal-safe string ops filling a real gap (avoiding culture-dependent defaults). |
| `StringIndenter` | public | **Internal** | `Indent`, `IndentToDepth`, `JoinLines` — small formatting helpers. `JoinLines` is decent but the rest is niche. Borderline, but the API isn't refined enough for public consumption (magic default of 3 spaces). |
| `TimeSpanBX` (core) | public | **Publish** | `MultiplyBy`, `DivideBy`, `FormatReadable`, `None` — solid general-purpose TimeSpan utilities. |
| `TimeSpanBX.FluentFactory` | public | **Publish** | `1.Seconds()`, `500.Milliseconds()`, etc. — widely popular fluent TimeSpan pattern. Clearly useful for any user. |
| `TimeSpanBX.EnumerableBX` | public | **Publish** | `Min`, `Max`, `Sum`, `Average` for `IEnumerable<TimeSpan>` — handy aggregation. |
| `UncatchableExceptionsGatherer` | public | **Internal** | Global mutable state for gathering exceptions from finalizers. Includes `TestingMonitor`. Pure testing/diagnostic infrastructure. |

## CollectionsBX/GenericBX

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `CollectionCE` | public | **Internal** | Single method `RemoveWhere`. Trivial, not substantial enough for public API. |
| `DictionaryBX` | public | **Publish** | `GetOrAdd`, `GetOrAddNewValue` — well-known missing methods from BCL dictionaries. Performance-conscious implementation. |
| `EnumerableBX` (main) | public | **Publish** | `Create`, `None`, `ChopIntoSizesOf`, `Flatten`, `ToReadOnlyList` — all solid general-purpose LINQ extensions. |
| `EnumerableBX.ForEach` | public | **Publish** | Standard `ForEach` with multiple overloads including indexed variant. Very commonly desired. |
| `IntBX.IterationSpecification` | public | **Publish** | `Through`, `Until`, `By` — elegant fluent integer sequence DSL. Well designed and useful. |
| `EnumerableBX.OfTypes` (in LinqBX/) | public | **Internal** | Multiple overloads returning `IEnumerable<Type>` from type parameters. Niche framework plumbing. |
| `EnumerableBX` (in CollectionsBX/) | public | **Internal** | Duplicate OfTypes overloads already in LinqBX. One set should be removed; either way, this is niche infrastructure. |
| `LinkedListBX` | public | **Internal** | `ValuesFrom`, `AddBefore`, `Replace` — `LinkedList<T>` is rarely used by external consumers. Very niche. |

## ComponentModelCE/DataAnnotationsCE

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `ValidatableObjectCE` | public | **Publish** | Type-safe `ValidationResult` creation from expressions. Fills a real gap in `IValidatableObject` usage. |

## IOBX

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `FileSystemInfoBX` | public | **Internal** | Base class requiring absolute paths. Used only as infrastructure for `DirectoryBX`/`FileCE`/`TextFile`. No external use case. |
| `DirectoryBX` | internal | **Internal** ✓ | Already internal. Wraps `DirectoryInfo` for `MachineWideSharedObject`. |
| `FileCE` | internal | **Internal** ✓ | Already internal. Thin wrapper over `FileInfo`. |
| `TextFile` | internal | **Internal** ✓ | Already internal. Read/write text files. |
| `PathBX` | internal | **Internal** ✓ | Already internal. Single `ReplaceInvalidCharactersWith` method. |

## LinqBX

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `CartesianProductGenerator` | public | **Internal** | Generates all combinations from multiple lists. Useful algorithm but niche. Primarily used for pluggable component test combinations internally. |
| `ExpressionUtil` | public | **Internal** | `ExtractFinalMemberInfo` from lambda expressions. Framework plumbing for expression analysis. Not general-purpose. |

## ReactiveBX

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `ObservableBX` | public | **Internal** | Single `Subscribe` extension with `Action<T>`. Trivial convenience wrapper. |
| `SimpleObservable<T>` | public | **Internal** | Lightweight `IObservable<T>` implementation for internal event infrastructure. Takes no lock (since 0.6.1-internal): it depends on nothing but the immutable collections of .NET. Not something external users should depend on. |
| `SimpleObserver<T>` | internal | **Internal** ✓ | Already internal. Trivial `IObserver<T>` adapter. |

## ReflectionBX

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `Constructor` (all nested types) | public | **Internal** | `For<T>.DefaultConstructor`, `WithArguments<T>`, `ForGenericType`, `Compile` — compiled constructor factories via expression trees and IL. Powerful but heavy framework plumbing. Tightly coupled to internal patterns (`IStaticInstancePropertySingleton`). Not general-purpose utility. |
| `TypeBX` | public | **Internal** | `Implements<T>`, `ClassInheritanceChain`, `IsOpenGenericType`, `GetFullNameCompilable`, `Is<T>` — reflection helpers used throughout Compze internals. Some methods are useful but the API surface is shaped around framework needs (e.g., `GetFullNameCompilable`, `ImplementsGenericInterface` caching). |
| `TypeMethods` / `TypeBX.Methods()` | public | **Internal** | `HasMeaningfulToStringOverride()` — very niche. Only useful for serialization/logging internals. |
| `Type<T>` / `TypeTExtensions` | public | **Internal** | `DeclaredType<T>()` returning `Type<T>` with `Operators` property for reflection-based operator access. Clever but niche. Tightly shaped around testing infrastructure (`Must` assertions). |
| `AssemblyBuilderCE` | public | **Internal** | Global shared `ModuleBuilder` for dynamic assembly generation. Pure infrastructure for IL emit. |
| `TypeBuilderCE` | public | **Internal** | `ImplementProperty`, `ImplementConstructor` — IL emit helpers. Pure framework plumbing. |

## TextBX

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `StringBuilderBX` | public | **Publish** | `AppendInvariant` with custom `InterpolatedStringHandler` for invariant-culture StringBuilder formatting. Well-implemented, fills a genuine gap. |

## ThreadingBX

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `SyncOrAsyncBX` | public | **Internal** | `AsAsync` for `Func<TResult>` — one-liner Task wrapper. Trivial bridge, only the public overload is meaningful and it's tiny. |
| `IAsyncLock` / `AsyncLock` | public | **Internal** | Reentrant async lock with timeout + deadlock diagnostics. Complex and well-made, but tightly coupled to internal `LockTimeout`/`WaitTimeout` types from `Compze.Threading`. The API design (nested class implementation) is not polished for general consumption. |
| `AsyncLockTimeoutException` | public | **Internal** | Exception with deferred stack-trace gathering via internal `IAwaitableMonitor`. Coupled to framework threading internals. |
| `MachineWideSharedObject<T>` | public | **Internal** | Cross-process shared state via file + named mutex. Powerful but highly specialized for the DB pool testing infrastructure. Depends on internal IO and threading types. |
| `CorruptionAction` enum | public | **Internal** | Only used by `MachineWideSharedObject`. |

## TransactionsBX

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `TransactionBX` | public | **Publish** | `OnCommittedSuccessfully`, `OnCompleted`, `NoTransactionEscalationScope` — useful general-purpose transaction extensions. Well designed. |
| `TransactionScopeBX` | public | **Publish** | `Execute`, `SuppressAmbient`, `ExecuteAsync` — clean transaction scope wrappers with proper defaults (Serializable, AsyncFlowOption). |
| `VolatileTransactionParticipant` | public | **Publish** | Abstract base class that gets `IEnlistmentNotification` right. The comment says it well: "tricky and failures hard to diagnose." Saves real pain. |
| `VolatileLambdaTransactionParticipant` | public | **Publish** | Lambda-based concrete version. Clean API for transaction hooks without custom classes. |
| `AmbientTransactionEnlistmentGuard` | public | **Internal** | Bridges transactions and usage guards. Framework-specific composition. |
| `VolatileLambdaTransactionParticipantExtensions` | internal | **Internal** ✓ | Already internal. |
| `TransactionInterceptorExtensions` (Testing/) | public | **Internal** | `FailOnPrepare` — testing utility for simulating transaction failures. Should be in test infrastructure, not public API. |

## UsageGuards

| Type | Visibility | Verdict | Rationale |
|------|-----------|---------|-----------|
| `IUsageGuard` | public | **Internal** | Interface for validating usage preconditions. Part of the internal component guard system. |
| `UsageGuard<TWrapped>` | public | **Internal** | Generic wrapper invoking guard before access. Framework-specific pattern. |
| `UsageGuard` (abstract) | public | **Internal** | Base class for guards. Framework-specific. |
| `SingleThreadUseGuard` | public | **Internal** | Forces single-thread access. Framework safety net. |
| `SingleTransactionUsageGuard` | public | **Internal** | Forces single-transaction access. Framework safety net. |
| `CombinationUsageGuard` | public | **Internal** | Composes multiple guards. Framework-specific. |
| `MultiThreadedUseException` | public | **Internal** | Exception for `SingleThreadUseGuard`. |
| `ComponentUsedByMultipleTransactionsException` | internal | **Internal** ✓ | Already internal. |

---

## Summary

### Recommended to remain Public (good fit for published NuGet)

These types provide genuine, general-purpose value to external consumers:

1. **`DateTimeBX`** — Safe DateTime handling
2. **`Disposable`** — Action-based IDisposable
3. **`EnumBX`** — Enum validation
4. **`IStaticInstancePropertySingleton<T>`** — Singleton pattern interface
5. **`ScopedChange`** — Temporary state changes
6. **`StringBX`** (both partials) — String utilities + ordinal-safe ops
7. **`TimeSpanBX`** (all partials) — TimeSpan utilities + fluent factory + aggregation
8. **`DictionaryBX`** — Dictionary extensions
9. **`EnumerableBX`** (main + ForEach + IntBX.IterationSpecification) — LINQ extensions
10. **`ValidatableObjectCE`** — IValidatableObject helpers
11. **`StringBuilderBX`** — Invariant-culture StringBuilder interpolation
12. **`TransactionBX`** — Transaction extensions
13. **`TransactionScopeBX`** — Transaction scope helpers
14. **`VolatileTransactionParticipant`** — Transaction participation base
15. **`VolatileLambdaTransactionParticipant`** — Lambda-based transaction hooks

### Recommended to move to Internal

These are implementation details, niche infrastructure, or not polished enough for public API:

1. **`CastBX`** — Trivial fluent cast
2. **`CompzeEnvironment`** — CI detection
3. **`DisposableBXCollections`** — Single trivial method
4. **`IntBX`** — Two trivial wrappers
5. **`LazyBX<T>`** — Opinionated Lazy replacement, couples to internal threading
6. **`ObjectBX`** — Grab-bag of tiny extensions
7. **`ReentrancyGuard`** — Niche, mutable state
8. **`StringIndenter`** — Unrefined API (magic defaults)
9. **`UncatchableExceptionsGatherer`** — Global mutable testing infrastructure
10. **`CollectionCE`** — Single trivial method
11. **`EnumerableBX.OfTypes`** (both versions) — Niche type-list generation
12. **`LinkedListBX`** — Rarely-used collection type
13. **`CartesianProductGenerator`** — Niche algorithm
14. **`ExpressionUtil`** — Expression tree plumbing
15. **`ObservableBX`** — Trivial convenience wrapper
16. **`SimpleObservable<T>`** — Internal event infrastructure
17. **`Constructor`** (all nested) — Compiled constructor plumbing
18. **`TypeBX`** — Reflection helpers shaped around framework needs
19. **`TypeMethods`** — Niche ToString check
20. **`Type<T>` / `TypeTExtensions`** — Operator reflection for testing
21. **`AssemblyBuilderCE` / `TypeBuilderCE`** — IL emit infrastructure
22. **`SyncOrAsyncBX`** — Trivial async bridge
23. **`IAsyncLock` / `AsyncLock`** — Coupled to internal threading
24. **`AsyncLockTimeoutException`** — Coupled to internal threading
25. **`MachineWideSharedObject<T>` / `CorruptionAction`** — DB pool testing infrastructure
26. **`AmbientTransactionEnlistmentGuard`** — Framework-specific composition
27. **`TransactionInterceptorExtensions`** — Testing utility
28. **`IUsageGuard`** and all UsageGuard types — Framework-internal safety system
29. **`FileSystemInfoBX`** — Infrastructure base class

### Score: ~15 types worth publishing, ~29 types better off internal

The project has a significant amount of pure framework infrastructure mixed in with genuinely useful general-purpose utilities. Moving the infrastructure types to `Compze.Internals.SystemCE.Core` would result in a leaner, more focused public package.
