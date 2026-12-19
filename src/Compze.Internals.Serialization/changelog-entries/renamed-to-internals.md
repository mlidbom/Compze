- **Breaking: renamed to Compze.Internals.Serialization, from Compze.Serialization.SystemTextJson,** whose last release is
  0.75.0-alpha. Internals marks a package for building Compze components: Compze's endpoints, the tevent store, the
  document db and the memory image state store each build their serializer on it. Its registrars are gone,
  `SystemTextJsonSerializer()` and the five that registered a component's serializer: each component now serializes with
  nothing declared, so an application needs no reference to this package, unless it names removed members.
- **`RemovedMembersAttribute` is here,** in the namespace `Compze.Internals.Serialization`, moved from Compze.Abstractions.
- **`ICompzeSerializer` is its API,** for the components built on it: `ICompzeSerializer.For(typeMap)` writes and reads a type
  map's types under Compze's rules, with rules of the component's own if it gives any, and
  `ICompzeSerializer.SkippingUnknownMembers(typeMap)` reads what a newer version of another process may have written.
- **`IStoredJson` reads stored JSON for what it holds:** what writing it again lost, and which members it holds a value in,
  for Compze.Serialization.Testing's samples. Compze.Abstractions is no longer a dependency.
