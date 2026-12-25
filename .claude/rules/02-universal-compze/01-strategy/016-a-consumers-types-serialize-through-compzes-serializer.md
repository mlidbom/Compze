# A component that stores or sends a consumer's types serializes them through Compze's serializer

Whatever Compze stores or sends of a consumer's types, such as taggregate snapshots, tevents, tessages and documents,
goes through Compze's serializer, in Compze.Internals.Serialization, a package of the fproj Compze.Infrastructure. Each
component builds its own serializer on it, such as the tevent store's `TeventStoreSerializer`. Never write an independent
serializer for a component, or use options the consumer passes in. Magnus decided this on 2026-11-29: "With compze
serialization renaming types is entirely free, the only cost being that each type needs one line in a file that maps it
to a guid." And: "I would NEVER have approved using something that threw away compze serializer's enormous advantage to
gain a little bit of performance and the ability to run AOT".

Compze's serializer provides what no other does:

- **Free renames:** a polymorphic value's `$type` contains its `TypeId` from the `ITypeMap`, never its .NET name.
- **Unmodified domain types:** private setters, get-only auto-properties and non-public constructors work without
  attributes on the consumer's types.
- **One set of rules** for everything Compze stores or sends.

A new component that needs to serialize a consumer's types builds its serializer on Compze's, as the tevent store's
`TeventStoreSerializer` and the memory image state store's `TaggregateSnapshotSerializer` do, with any rules of its own,
such as the tevent store's rule to omit what it stores in separate columns.

## What the rule doesn't cover

- **Compze's internal data,** whose types no consumer renames, may use whichever serializer is fastest or has the fewest
  dependencies: DbPool's machine-wide state (MemoryPack), Compze.Threading.Interprocess's interprocess objects, the
  Tessaging transport's endpoint advertisement, the memory image state store's commit journal.
- **A cache rebuilt from what Compze's serializer stored,** such as the memory image state store's MemoryPack cache: the
  stored data remains the source of truth, and a cache that no longer matches costs one rebuild.
- **Code that neither stores nor sends the data,** such as Compze.Must serializing a value for an assertion's message.
