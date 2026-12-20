- **Upgrade pinned dependencies with Compze.** Earlier Compze builds can fail at run time with the
  new packages because four members of `TypeIdentifiers.ITypeMap` were renamed and `ITypeMapCE.AssembliesOfItsTypes()`
  was removed. Recompile with Compze.TypeIdentifiers 0.72.0-alpha, Compze.Internals.TypeIdentifiers.Interning 0.73.0-alpha,
  Compze.Internals.Serialization 0.79.0-alpha and the Compze.Internals.Sql and Compze.Sql packages at 0.80.0-alpha.
- `ITypeMap.Assemblies` lists the assemblies the map was built from, including those whose mappers map no types.
  On `TypeIdentifiers.ITypeMap`, use `ITypeMap.MappedTypes` for `ITypeMap.TypesMappedToAGuidOfTheirOwn`,
  `ITypeMap.MappedOpenGenericTypes` for `ITypeMap.OpenGenericTypesMappedToAGuidOfTheirOwn`,
  `ITypeMap.StableNamedAssemblyTypes` for `ITypeMap.TypesOfTheAssembliesDeclaredStableNamed` and
  `ITypeMap.IsStableNamed` for `ITypeMap.KeepsTheNameOf`.
- Remove calls to `TypeMapBuilder.UseStableNameStrategyForAssemblyContaining<T>()` for framework assemblies.
  Those calls now throw. Framework types already use their .NET names.
