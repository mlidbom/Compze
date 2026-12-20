- **Upgrade pinned dependencies with Compze.** Earlier Compze builds can fail at run time with the
  new packages because four members of `TypeIdentifiers.ITypeMap` were renamed and `ITypeMapCE.AssembliesOfItsTypes()`
  was removed. Recompile with Compze.TypeIdentifiers 0.72.0-alpha, Compze.Internals.TypeIdentifiers.Interning 0.73.0-alpha,
  Compze.Internals.Serialization 0.79.0-alpha and the Compze.Internals.Sql and Compze.Sql packages at 0.80.0-alpha.
- **Samples now record the serialized data version of an assembly even when its mapper maps no types.**
  Declare that assembly in `ISerializationSamples.In`. The check reads an earlier sample with no recorded version
  for that assembly as version 0. If the sample was stored at a later version, record it in the sample first.
