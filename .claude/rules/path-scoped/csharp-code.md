---
paths:
  - "**/*.cs"
---

# C# code conventions for Compze

The design principles — OO, everything-in-its-place, naming, comments — live in the universal rules
(`01-universal-shared`). Formatting and idiom-level style — indentation, braces, `var`, expression bodies,
casing, namespace = folder path, collection expressions, and the like — is enforced by the ReSharper/Rider
profile and surfaces automatically through the code-intelligence MCPs as inspections (with quick-fixes), so
it is not documented here. This file holds only what the tooling can't know: Compze's library conventions
and design rules no inspection covers.

## Contracts & null handling

- **Nullable reference types enabled** in all projects.
- Use Compze.Internals.Contracts' asserters, `Contract.Argument`, `Contract.State` and `Contract.Invariant`:
  - `Argument.Assert(condition)` and `Argument.NotNull(value)`: an `ArgumentAssertionFailedException`, which is an
    `ArgumentException`, or an `ArgumentNullException` for a null.
  - `State.Assert(condition)`, `State.NotNull(value)` and `State.NotDisposed(...)`: a `StateAssertionFailedException`,
    which is an `InvalidOperationException`.
  - `Invariant.Assert(condition)`: an `InvariantAssertionFailedException`.
  - `Assert` takes a message where the condition's source text, which it reports, isn't message enough: one interpolated
    string, `$"…{value}"`, formatted only if the assertion fails, also when it has no values, `$"…"`. A plain string
    doesn't compile, nor does an interpolated string joined with a plain one. A message that takes real work is a
    lambda, `() => …`.
- A project's `.GlobalUsings.cs` usually has `global using static Compze.Internals.Contracts.Contract;`, so that `Argument`
  and `State` need no `Contract.` prefix; the assertion methods are extension methods, which need
  `using Compze.Internals.Contracts;`.
- In an expression, `value._assert().NotNull()` asserts a value and returns it as not null.
- Prefer these over manual if clauses and throwing.

## Extension methods

- Cross-cutting helpers, and logic that operates on a type it doesn't own, become extension methods —
  usually on that type or its interface — for discoverability.
- **A bux's classes carry BX:** the extensions of another library's type, `StringBX`, `TypeBX`, `DbCommandBX`. Our own
  interface implemented over a BCL type is no bux, and has no mark: `IAsyncLock`.
- **A mixin's class carries MI:** extension members that are part of the main API of a type of ours, declared beside the
  type in its own package, are in `{TypeName}MI`: `ITaggregateReferenceMI`, `IExactlyOnceTommandHandlerRegistrarMI`.
- **Extensions that another package adds to a type of ours are in `{TypeName}{Feature}Extensions`,** .NET's suffix: a
  testing package's `EndpointBuilderTestingExtensions`, a storage format's `TaggregateFilesBuilderMemoryPackExtensions`.
  No class of extensions ends in `CE`.
- **Use extension blocks, not the old `this T @this` syntax**, and always name the receiver `@this` —
  making it instantly recognizable:
  ```csharp
  extension(ContractAsserter @this)
  {
     public ContractAsserter NotNull<T>([NotNull] T? value, ...) { ... @this.ThrowNull(...); ... }
  }
  ```
- "Language-like" functional helpers are lowercase: `caf()`, `then()`, `mutate()`, `tap()`.

## Async

- **`.caf()`** instead of `.ConfigureAwait(false)`, and `.caf(options)` instead of `.ConfigureAwait(options)` — apply to every
  `await` in library code. Besides not capturing the synchronization context, it resumes on the thread pool, so that the
  code after an await never runs on a thread outside the pool that completed the task (`ConfigureAwaitBX`'s documentation
  says why, and what it costs).

## No records

- **Do not use `record` or `record struct`.** Records encourage treating types as dumb data bags,
  discouraging proper OO design with encapsulation and behavior.
- If value equality is genuinely needed, implement `IEquatable<T>` explicitly.

## Primary constructors

- Create explicit fields for the arguments; do **NOT** use primary-constructor argument capturing.

## Default interface methods (mixins)

This codebase uses **default interface methods and extension methods extensively** as a mixin pattern. Interfaces often contain many convenience overloads and helper methods implemented as defaults that delegate to a small number of abstract members.

**Always check interfaces for default method implementations AND extension methods** before assuming a method doesn't exist or writing workarounds.

```csharp
// Abstract — the only members implementors need to provide
IDisposable TakeReadLock(TimeSpan? timeout = null);
IDisposable TakeUpdateLock(TimeSpan? timeout = null);

// Default — delegates Action overload to Func overload
unit Read(Action action, TimeSpan? timeout = null) => Read(action.ToFunc(), timeout);

// Default — delegates to abstract TakeReadLock
TReturn Read<TReturn>(Func<TReturn> func, TimeSpan? timeout = null)
{
   using(TakeReadLock(timeout)) return func();
}
```

## Collections

- Expose immutable types for outward-facing data: `IReadOnlyList<T>`, `IReadOnlyDictionary<K,V>`, `IReadOnlySet<T>`.

## File organization

- Generally one primary type per file; nested classes and related small types in the same file are fine.
- Partial classes split across files using `ClassName.Aspect.cs` naming.
- Underscore-prefix filenames (`_MessageTypes..Interfaces.cs`) for grouped/supporting types.
- `_docs/` subdirectories for co-located documentation.

## Tagged comments never in a doc comment

The catalog's rules on [tagged todo comments](../01-universal-shared/code-standards/062-tagged-todo-comments.md) and on
[when to break the rules](../01-universal-shared/code-standards/020-when-to-break-the-rules.md) put a comment about a
whole member or type in its doc comment. Not in Compze:

- **Never in a doc comment.** Doc comments are published, in a package's documentation file and on the website, and
  tagged comments are for us alone. Magnus, 2026-11-25: "We do NOT want our todo comments in published docs EVER."
- When what a tagged comment concerns is the whole member or type, such as a type to be replaced, it goes first in that
  member's or type's body; an expression-bodied member gets a block body for it. A `rationale:violation-approved:`
  comment for an exception that is the whole member or type goes there too.
