# A component that stores or sends a consumer's types serializes them through Compze's serializer

Whatever Compze keeps or sends of a consumer's types, such as taggregate snapshots, tevents, tessages and documents, goes
through Compze's serializer: the serializers Compze.Serialization.SystemTextJson registers behind Compze's internal
serializer interfaces, such as `ITeventStoreSerializer`. Never a serializer of the component's own, nor options the
consumer passes in. Magnus decided it on 2026-11-29: "With compze serialization renaming types is entirely free, the only
cost being that each type needs one line in a file that maps it to a guid." And: "I would NEVER have approved using
something that threw away compze serializer's enormous advantage to gain a little bit of performance and the ability to
run AOT".

What Compze's serializer gives that no other does:

- **Free renames:** a polymorphic value's `$type` holds its `TypeId` from the `ITypeMap`, never its .NET name.
- **Domain types as they are:** private setters, get-only auto-properties and non-public constructors, with no
  attributes on the consumer's types.
- **One set of rules** for everything Compze keeps or sends.

A new component that needs to serialize a consumer's types gets an internal seam of its own, which
Compze.Serialization.SystemTextJson implements and registers, as `ITeventStoreSerializer` and `ITaggregateSnapshotSerializer`
are.

## What the rule doesn't cover

- **Compze's own plumbing,** whose types no consumer renames, may use what is fastest or has the fewest dependencies:
  DbPool's machine-wide state (MemoryPack), Compze.Threading.Interprocess's interprocess objects, the Tessaging transport's
  endpoint advertisement, the memory image state store's commit journal.
- **A cache rebuilt from what Compze's serializer stored,** such as the memory image state store's MemoryPack cache: the
  stored data stays the truth, and a cache that no longer fits costs one rebuild.
- **What neither stores nor sends,** such as Compze.Must serializing a value for an assertion's message.
