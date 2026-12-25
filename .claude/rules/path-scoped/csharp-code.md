---
paths:
  - "**/*.cs"
---

# C# code conventions for Compze

The design principles — OO, everything-in-its-place, naming, comments — are in the universal rules
(`01-universal-shared`). Formatting and idiom-level style — indentation, braces, `var`, expression bodies, casing,
namespace = folder path, collection expressions, and the like — is enforced by the ReSharper/Rider profile and reported
automatically through the code-intelligence MCPs as inspections (with quick-fixes), so it is not documented here. This
file contains only what the tooling can't know: Compze's library conventions and design rules no inspection covers.

## Contracts & null handling

- **Nullable reference types are enabled** in all projects.
- Use Compze.Internals.Contracts' asserters, `Contract.Argument`, `Contract.State` and `Contract.Invariant`:
  - `Argument.Assert(condition)` and `Argument.NotNull(value)` throw an `ArgumentAssertionFailedException`, which is an
    `ArgumentException`, or an `ArgumentNullException` for a null.
  - `State.Assert(condition)` and `State.NotNull(value)` throw a `StateAssertionFailedException`, which is an
    `InvalidOperationException`.
  - `Invariant.Assert(condition)` throws an `InvariantAssertionFailedException`.
  - `Assert` reports the condition's source text. Where that isn't sufficient, pass a message: one interpolated string,
    `$"…{value}"`, or `$"…"` when it has no values, formatted only if the assertion fails. A plain string doesn't
    compile, nor does an interpolated string joined with a plain one. If creating the message requires real work, pass a
    lambda, `() => …`.
- A project's `.GlobalUsings.cs` usually has `global using static Compze.Internals.Contracts.Contract;`, so that `Argument`
  and `State` need no `Contract.` prefix; the assertion methods are extension methods, which need
  `using Compze.Internals.Contracts;`.
- In an expression, `value._assert().NotNull()` asserts a value and returns it as not null.
- Prefer these to manual if statements that throw.

## Extension methods

- Write cross-cutting helpers, and logic that operates on a type it doesn't own, as extension methods — usually on that
  type or its interface — for discoverability.
- **A bux's classes end in BX:** the extensions of another library's type, `StringBX`, `TypeBX`, `DbCommandBX`. Our own
  interface implemented over a BCL type is not a bux, and has no suffix: `IAsyncLock`.
- **A mixin's class ends in MI:** extension members that are part of the main API of one of our types, declared beside
  the type in its own package, are in `{TypeName}MI`: `ITaggregateReferenceMI`, `IExactlyOnceTommandHandlerRegistrarMI`.
- **Extensions that another package adds to one of our types are in `{TypeName}{Feature}Extensions`,** .NET's suffix: a
  testing package's `EndpointBuilderTestingExtensions`, a storage format's `TaggregateFilesBuilderMemoryPackExtensions`.
  No extension class ends in `CE`.
- **Use extension blocks, not the old `this T @this` syntax**, and always name the receiver `@this` —
  making it instantly recognizable:
  ```csharp
  extension(ContractAsserter @this)
  {
     public ContractAsserter NotNull<T>([NotNull] T? value, ...) { ... @this.ThrowNull(...); ... }
  }
  ```
- "Language-like" functional helpers are lowercase: `caf()`.

## Async

- Use **`.caf()`** instead of `.ConfigureAwait(false)`, and `.caf(options)` instead of `.ConfigureAwait(options)`, on
  every `await` in library code. Besides not capturing the synchronization context, it resumes on the thread pool, so
  the code after an await never runs on a non-pool thread that completed the task (`ConfigureAwaitBX`'s documentation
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

For example, in Compze.Threading's `IAwaitableCriticalSection`:

```csharp
// Abstract — implementors must provide these
IReadLock TakeReadLock(CancellationToken cancellationToken = default, LockTimeout? timeout = null);
IUpdateLock TakeUpdateLock(CancellationToken cancellationToken = default, LockTimeout? timeout = null);

// Default — delegates Action overload to Func overload
Unit Update(Action action, CancellationToken cancellationToken = default, LockTimeout? timeout = null) => Update(action.ToFunc(), cancellationToken, timeout);

// Default — delegates to abstract TakeReadLock
TReturn Read<TReturn>(Func<TReturn> func, CancellationToken cancellationToken = default, LockTimeout? timeout = null)
{
   using(TakeReadLock(cancellationToken, timeout)) return func();
}
```

## Collections

- Expose immutable types for outward-facing data: `IReadOnlyList<T>`, `IReadOnlyDictionary<K,V>`, `IReadOnlySet<T>`.

## File organization

- Generally, declare one primary type per file; nested classes and related small types in the same file are fine.
- Partial classes are split across files named `ClassName.Aspect.cs`.
- Prefix filenames with an underscore (`_MessageTypes..Interfaces.cs`) for grouped/supporting types.
- Put co-located documentation in `_docs/` subdirectories.

## Never put a tagged comment in a doc comment

- **Never put one in a doc comment.** Doc comments are published, in a package's documentation file and on the website,
  and tagged comments are only for us. Magnus, 2026-11-25: "We do NOT want our todo comments in published docs EVER."
- When a tagged comment concerns a whole member or type, such as a type to be replaced, put it first in that member's or
  type's body; give an expression-bodied member a block body for it. Put a `rationale:violation-approved:` comment there
  too when the exception is the whole member or type.
