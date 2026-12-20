# Sealed id types: three ids, no hierarchy

Magnus's decision, on compze-owner-rep's topic 30 (2026-11-30), forwarded by compze-owner-rep: Compze's id types lose
their inheritance. This document records the design calls the brief left to the haigent doing the work, and the
increments it is built in. Branch `sealed-ids`, from main `5cab34908`.

## The decision

- **Three sealed id types, with no hierarchy:** `EntityId` for everything on the entity side (entities, tentities,
  taggregates and the entities nested in them), `TessageId` for tessages, tevents included, and `EndpointId` for
  endpoints.
- **Equality by exact type and value only.**
- **What goes:** `TentityId`, `TaggregateId`, and `EntityId<TPrimitive>`.
- **Why:** identity belongs to Entity; what Tentity and Taggregate add says nothing about identity. A tevent's id
  already is its `TessageId`. And the hierarchy made the generic hierarchies of tentities, taggregates and tevents
  "HELL" to work with (Magnus).
- **Equality is broken today:** ids are equal when one type is assignable to the other, so with JAStudio's ids
  `VocabId(g) == NoteId(g) == KanjiId(g)`, yet `VocabId(g) != KanjiId(g)`, and the result of a `HashSet` lookup depends on insertion order.
- **Consumers aren't advised to write id types of their own.** They use Compze's.

## The design calls

### 1. No base type: each id implements its equality itself

`ValueWrapper<TValue>` doesn't stay as their base, and goes with `EntityId<TPrimitive>`, its only subclass.

- **A shared base is a hierarchy too.** Its `==` takes two `ValueWrapper<Guid>`s, so `entityId == tessageId` compiles,
  and is false at run time. With each id declaring its own `==`, comparing two kinds of id fails to compile.
- **Nothing else uses it,** in Compze or in JAStudio, Deskmancer or Cloyt. A consumer that wants a value wrapper
  has records, which do the job better: see "Compze has only what improves on the BCL".
- **The cost:** three small classes that each implement `IEquatable<T>`, `==`, `GetHashCode` and `ToString` over a
  `Guid`. They mean three different things, which is what the decision is about.

Each is a `sealed class` with a constructor taking the `Guid`, which it asserts isn't `Guid.Empty`, a get-only `Value`,
and a static `New()`. Not a record: a record adds `with`, `Deconstruct` and an `EqualityContract` property that the
serializers' contract resolvers would have to be checked against, and buys nothing over the dozen lines. Not a struct:
`default` would be an id of `Guid.Empty`, which every id asserts it never is.

### 2. The generic key goes from the entity base types

`Entity<TEntity, TKey>`, `IEntity<TKeyType>` (in `IHasPersistentIdentity.cs`) and `EntityId<TPrimitive>` exist for ids
of other primitives, which only specifications use, and `IPersistentEntity.cs` already says that Compze allows only
`Guid` ids for what its infrastructure manages.

- **`IEntity`** declares `EntityId Id`. `IEntity<TKeyType>` goes.
- **`Entity<TEntity>`** is the one base class, with an `EntityId Id`: `Entity<TEntity, TKey>` folds into it.
- **`VersionedEntity<T>`** takes an `EntityId`.
- **The document db** constrains its documents to `IEntity`, where it said `IEntity<Guid>`, and
  `IDocumentDbReader.GetAll` takes `IEnumerable<EntityId>`, where it took `IEnumerable<EntityId<Guid>>`. Whether the
  document db's other methods should take `EntityId`s rather than `Guid`s is outside this effort
  (`dev_docs/TODO/document-id-guid-vs-string.md` is about its ids already).

### 3. The generic hierarchies lose the id type parameter

An entity nested in a taggregate, or in a tomponent, or in a query model, has an id of a type parameter today,
`TEntityId : struct`, so its id is a `Guid`, an `int` or whatever struct the consumer chose. Under the decision it is an
`EntityId`, like every entity's. So the parameter goes from every type that carries it only to pass it on:

- `Taggregate<…>.Entity<…>` and `.RemovableEntity<…>`, `TeventiveComponent<…>.Entity<…>` and `.RemovableEntity<…>`,
  `Tentity<…>`, `TeventiveRemovableEntity<…>`, `SelfGeneratingQueryModel<…>.Entity<…>` and its removable entity;
- `IReadOnlyEntityCollection<TEntity, TEntityId>`, which becomes `IReadOnlyEntityCollection<TEntity>`, and
  `IEntityCollectionManager<…>`, `EntityCollection<…>` and `RoutedEntityCollection<…>`;
- the interfaces formerly declared as `IGetSetTaggregateEntityTeventEntityId<TEntityId, …>` and
  `IGetTaggregateEntityTeventEntityId<…, TEntityId>`, now `Tevents.ITeventEntityIdGetterSetter<TTeventImplementation, TTevent>`
  and `Tevents.ITeventEntityIdGetter<TTevent>`, which get and set an `EntityId`.

**The getter/setter interfaces stay, with one type parameter fewer.** They don't exist to carry an id type: they say
where on the entity's tevents its id is, which the consumer declares, as a property of its own name on its tevent
interface (`AddressId` on `IUserTevent.IAddress`). A property Compze declared, such as an `ITentityTevent.TentityId`,
can't replace them: a tevent of an entity nested in another entity carries both entities' ids, and is a tevent of both.
Whether the getter/setter should become two functions the entity declares, as its `refactor:` comment suggests, is a
question of its own, outside this effort.

`TKey` of `ITaggregateIndex<TTaggregate, TKey>` is no id type: it is whatever key the consumer files taggregates by.

### 4. Each id carries its own System.Text.Json converter, internal

`EntityIdJsonConverter` was public so that a consumer's own id types could carry it. With no such types, each sealed id
carries a converter of its own, internal to its assembly: `EntityId` in Compze.Abstractions, `TessageId` in
Compze.Tessaging.Abstractions, `EndpointId` in Compze.Tessaging. Each writes the id as its `Guid`'s string, as a value
and as a dictionary key, as today. `IdTypeJsonConverterPolicy`, which checked that every subtype carried the converter,
goes: the specifications of the three ids' serialization cover them.

### 5. What only the inheritance needed goes

- **The type mappings of `TentityId` and `TaggregateId`** go with the types, but their GUIDs remain readable: see 6.
- **`RequireMappedTypesFromAssemblyContaining<TentityId>()`** in the three Newtonsoft serializers stays, as
  `RequireMappedTypesFromAssemblyContaining<EntityId>()`: an id is never written with a `$type` any more, but what was
  written with one must still read, and the retired GUIDs are Compze.Abstractions' mappings.
- **`EntityIdJsonConverter`'s handling of subtypes** goes with the public converter: see 4.
- **`When_serializing_polymorphic_wrapper_objects`** and the specifications of consumer id types (`NoteId`,
  `OrderNumber`, `PersonId`, the sample's `AccountId`) go, or move to `EntityId`.
- **`ReadValueWrapperKeysBack`** is on the branch `harmonize-serialization`, not on main. It finds an id as a dictionary
  key by its `ValueWrapper<>` base, which goes. Whichever of the two branches reaches main second adapts it: it reads
  each key through the dictionary's own key type, which, with sealed ids, is always the key's type, so its remark about
  keys of a derived type goes too.

### 6. Stored data reads: the retired GUIDs read as `EntityId`

What Newtonsoft stored writes an id as an object, `{"Value": "…"}`, with a `$type` when the id was of another type than
the member declared: a `TaggregateId` in a member declared `EntityId` or `TentityId`, or in a `List<EntityId>`. Its
`$type` holds the type's GUID from the type map: `5d87bfa3-…` for `TaggregateId`, `a1d63763-…` for `TentityId`,
`0469d68b-…` for `TessageId`.

- **Compze.TypeIdentifiers learns to read a retired type's GUID as another type:**
  `IAssemblyTypeMappingRegistrar.ReadRetiredTypeAs<T>(string retiredTypeId)`. A `$type` holding it, alone or as a
  generic argument, resolves to `T`, and `T` is written with the GUID of its own mapping, which the assembly must declare.
  A retired GUID collides with a mapped one as two mapped ones do. It is general: merging two mapped types into one is a
  refactoring the type map should make as free as renaming one.
- **Compze.Abstractions maps `EntityId`** to a GUID of its own, `ba8578e1-f907-4470-ba0e-9c7606996581`, and retires the
  GUIDs of `TentityId` and `TaggregateId` to it. `TessageId` retains its mapping, so a `TessageId` held in a member now
  declared `TessageId` still reads.
- **The formats don't change:** Newtonsoft writes an id as `{"Value": "…"}` and System.Text.Json as the `Guid`'s string,
  as before. Changing Newtonsoft's would need a reader of both forms, for no gain this effort needs.
- **A consumer's own id types** were never mapped, so no stored `$type` names one: Compze's serializer rejects writing
  an unmapped type's `$type`. JAStudio maps none of `NoteId`, `VocabId`, `KanjiId` and `SentenceId`. What it stored of
  them reads as `EntityId` once it declares its members as `EntityId`.
- **The migration reader of `harmonize-serialization-migration`,** `ReadingOnceWhatAnEarlierSerializerWrote`, reads
  with the consumer's own System.Text.Json options, which read an `EntityId` through its converter, in the format they
  wrote it in. It needs no change.
- **The System.Text.Json spike** (`spike-system-text-json`): its four failing specifications are of polymorphic ids,
  which go.

### 7. Public names

`EntityId`, `TessageId` and `EndpointId` retain their snames. New: `ReadRetiredTypeAs<T>` on
`IAssemblyTypeMappingRegistrar`, marked `review-naming:`.

## What it costs consumers

- **JAStudio:** `NoteId`, `VocabId`, `KanjiId` and `SentenceId` become `EntityId`. It loses the cross-type equality,
  which was the broken part, and the static type that distinguished a vocab's id from a kanji's. `VocabId.Shared`, its interning
  of a vocab's ids, has to find another home. Its stored data reads unchanged (6).
- **Cloyt:** replaces `TaggregateId` with `EntityId`.
- **An entity nested in a taggregate** has an `EntityId` where it had a `Guid` or another struct: the type arguments
  lose the id type, and the tevents' id properties become `EntityId`s. A stored tevent wrote a `Guid` id as a string,
  and an `EntityId` reads only from `{"Value": "…"}`, so a tevent store holding tevents of nested entities can't read
  them after the change. Compze is greenfield, and JAStudio's and Cloyt's nested entities are stored in memory
  image state stores. I'll check what they hold before that increment, and report it if it matters.

## Increments

Each builds with no warnings, passes the whole suite on threadripper, and is committed and pushed.

1. **Compze.TypeIdentifiers: `ReadRetiredTypeAs<T>`,** with its specifications.
2. **`TentityId` and `TaggregateId` fold into `EntityId`:** every use of them is an `EntityId`; `EndpointId` derives
   from `EntityId` for now; the retired GUIDs read as `EntityId`.
3. **The ids are sealed:** `EntityId`, `TessageId` and `EndpointId` are sealed, with no base, and equal by exact type
   and value. `EntityId<TPrimitive>`, `ValueWrapper<TValue>` and the generic key go; each id gets its internal
   System.Text.Json converter; the polymorphic-id specifications go.
4. **Nested entities' ids are `EntityId`s,** and the id type parameter goes from the generic hierarchies.
5. **The published documentation and the sample** say it, and each package's changelog has its breaking changes (each
   increment adds to the changelogs of what it changes).

## As built

- **1, `06e83c525`:** `ReadRetiredTypeAs<T>` as designed. The registrar checks that `T` is mapped in the same declaration; the
  builder checks a retired GUID against every mapped one, in either order.
- **2:** a rename to a placeholder name, by Royder, then a text replacement of the placeholder: so that the type was replaced
  and the properties named `TaggregateId`, such as `ITaggregateTevent.TaggregateId`, retained their snames. Id equality is
  by exact type from this increment on, a step early, so that no specification sees `EntityId(g) == TessageId(g)`.
  What only the inheritance needed went with it: `ITaggregate` and `Taggregate` re-declared `Id` as a `TaggregateId`. The
  sample's `AccountId`, and its validation attribute that checked that an `AccountId` is an id, are gone.
- **3:** as designed. Each id's converter sits in its assembly's `_private`: `Compze.Abstractions._private`,
  `Compze.Tessaging._private` (Compze.Tessaging.Abstractions) and `Compze.Tessaging.Endpoints._private`. The last made
  `_private.HandlerAvailability…` in `EndpointBuilder` resolve to the new namespace, so that one reference is fully
  qualified now. `Entity<TEntity, TKey>` folded into `Entity<TEntity>`, in `Entity.cs`; the files `IPersistentEntity.cs` and
  `VersionedTentity.cs` are named after what they hold now, `IEntity.cs` and `VersionedEntity.cs`. The Compze.Must
  specifications that used `ValueWrapper<int>` as any value with value equality use `EntityId`.
- **4:** as designed, and the shared tentities too: `ISharedTentityTevent` is no longer generic and declares
  `EntityId EntityId`, which a Compze-declared property can do there, as shared tentities don't nest. `ITeventEntityIdGetter.GetEntityId` returns an
  `EntityId?`: null until the entity publishes the tevent, so a tevent class initializes its id property with `null!`,
  as `TaggregateTevent` does its `TaggregateId`. `IReadOnlyEntityCollection`'s indexer went at first,
  as CA1043 warns of an indexer by anything but an integer or a string; Magnus had it back, with CA1043 suppressed on it:
  an entity collection is a store keyed by `EntityId`, as a dictionary is by its key (2026-11-30). The specifications of the composite
  taggregate with `int` ids, `CompositeTaggregates.IntegerId`, are `CompositeTaggregates.NestedEntities` now, on
  `EntityId`s. The published examples' `ReviewId`, a struct id of the example's own, is gone.

### Found while building 4: Cloyt numbers its topics by their nested entity id

Cloyt's `TopicList` represents its topics as nested entities whose id is the topic's number, an `int`
(`IGetSetTaggregateEntityTeventEntityId<int, Topic, …>` at the time, `TheTopicNumbered(int)`), and its rows restore each topic by that
number. Under the decision a topic needs an `EntityId` of its own, with its number a property of the topic, and its
stored rows a `Guid` for each topic, which they don't hold: Cloyt derives or adds one when it takes the release.
This is the cost of nested entities' ids being `EntityId`s for a consumer that keyed them naturally; `IEntity`'s
documentation already said such keys belong in a property of their own.
