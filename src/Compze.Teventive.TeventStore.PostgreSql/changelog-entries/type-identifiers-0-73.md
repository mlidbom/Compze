- **Requires the type id interner at 0.74.0-alpha and its SQL backends at 0.73.0-alpha, breaking releases of theirs, on
  Compze.TypeIdentifiers 0.73.0-alpha.** Raise them together: an earlier backend fails at run time with the new
  interner, and NuGet doesn't warn of it.
  Code that calls the interner directly renames its calls: `ITypeIdInterner.GetInternedIds`,
  `ITypeIdInterner.GetLoadedInternedIds` and `IInternerWriteSession.FindCurrentName`. An assembly that declares its type
  mapper exhaustive writes `IsExhaustive = true` where it wrote `MapsEveryTypeThatCanBeAValue = true`. Stored ids and
  the interner's tables are unchanged.
  See the [interner's changelog](https://github.com/mlidbom/Compze.TypeIdentifiers/blob/Compze.Internals.TypeIdentifiers.Interning/v0.74.0-alpha/src/Compze.Internals.TypeIdentifiers.Interning/CHANGELOG.md#0740-alpha).
