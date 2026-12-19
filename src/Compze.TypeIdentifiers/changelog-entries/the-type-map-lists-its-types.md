- `ITypeMap` lists the types it can list in advance: `TypesMappedToAGuidOfTheirOwn`, `TypesOfTheAssembliesDeclaredStableNamed` and
  `OpenGenericTypesMappedToAGuidOfTheirOwn`, and says with `KeepsTheNameOf` which types' ids are their .NET names. A serializer that must
  know beforehand every type a value may have, such as one built on System.Text.Json's polymorphism, needs them.
