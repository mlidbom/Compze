# Teventive, the tevent store, DocumentDb and supporting libraries

The internal terms for [renaming-drive-teventive-and-stores](pow:3d63a08e3dcc3f67400939f503bcafbe)
follow the [term sheet](../term-sheet.md).

## Tevent store

| Previous type | Current type | Responsibility |
|---|---|---|
| `TeventTableMigration.NothingHeld` | `TeventTableMigration.NoOpStoreLock` | Represents exclusive use when no lock is needed |
| `TeventTableMigration.TeventRewriting` | `TeventTableMigration.TeventRewriter` | Rewrites and verifies a stored tevent |
| `_private.AssertMigrationsAreIdempotentTeventModifier` | `_private.MigrationIdempotenceValidator` | Rejects any modification on a second migration pass |
| `CompleteTeventStoreStreamMutator.OnlySerializeVersionsMutator` | `CompleteTeventStoreStreamMutator.TaggregateVersionAssigner` | Assigns successive versions per taggregate in a stream without migrations |
| `CompleteTeventStoreStreamMutator.RealMutator` | `CompleteTeventStoreStreamMutator.TeventMigrationMutator` | Applies migrations to a stream |

- The store **persists** a taggregate as its history. A read **restores** the instance from that history.
  A unit of work **holds** the instance and **subscribes** to its tevent stream.
- A creation tevent identifies a **declared class**. A **distinctive tevent interface** distinguishes the
  histories of that class from those of every other declared class.
- A read **updates the cached history** with rows after the last inserted version. Persisted migrations can
  invalidate that history. An append uses the **history before append** from the transaction.
- **Configure** a history or taggregate lock command. **Take** a taggregate lock. A **batch row count**
  determines whether to read another batch. A **read order** has precision and scale.
- The **effective tevent filter** selects the rows a migration reads. The serializer **requires tevent type
  mappings** and **ignores properties stored in SQL columns**.

## Teventive

| Previous type | Current type | Responsibility |
|---|---|---|
| `_private.TaggregateClassDeclarationsOfAStore` | `_private.StoreTaggregateClassDeclarations` | The class declarations of one store |
| `_private.TaggregateReferenceOfAStore` | `_private.StoreBoundTaggregateReference` | Reference equality by store and taggregate id |
| `_private.ITeventiveInATaggregate` | `_private.ITaggregateRestoreState` | Indicates whether the taggregate is being restored |
| `_internal.TeventsAsTheirTaggregateClassPublishesThem` | `_internal.TaggregateTeventWrapper` | Wraps a tevent as its taggregate class would |
| `TaggregateTypeValidator.ValidatorFor` | `TaggregateTypeValidator.TypeValidator` | Validates one taggregate type |
| `EventDispatching.CallMatchingHandlersInRegistrationOrderTeventDispatcher` | `EventDispatching.RegistrationOrderTeventDispatcher` | Dispatches to matching handlers in registration order |

- **Resolve a store** for a declared class. **Create an instance** from a factory or root registration.
  A lookup can report a mismatch between the **requested class** and the **actual class**.
- **Get or create** the ambient unit of work and each store session. **Idle callbacks** run after the outermost
  call. A publication failure prevents preparation. Cancellation rolls back the transaction.
- **Deliver pending tevents** to stream observers in publication order after the publish cascade.
  Delivery includes tevents queued by earlier observers. The delivery limit bounds additional publications.
- **Restore a snapshot**, compare **state fields**, and compare **entries in creation order** for entity
  collections. Lazy values are compared by value.
- **Resolve tevent routes** by wrapper type. A part route connects a component or entity collection.
  Subscription changes **clear the handler cache**.

## Analyzers and code fixes

| Previous type | Current type | Responsibility |
|---|---|---|
| `TeventClassAnalyzer.CheckOfTheClass` | `TeventClassAnalyzer.TeventClassAnalysis` | Class hierarchy membership and declared interfaces |
| `TeventInterfaceAnalyzer.CheckOfTheInterface` | `TeventInterfaceAnalyzer.TeventInterfaceAnalysis` | Nesting and inheritance at each level |
| `TeventInterfaceAnalyzer.CheckOfTheBases` | `TeventInterfaceAnalyzer.BaseInterfaceAnalysis` | Individual base interface declarations |
| `_internal.TeventClassesOfTheAssembly` | `_internal.AssemblyTeventClasses` | Tevent class lookup in an assembly |
| `_private.PropertiesTheSerializerReadsBack` | `_private.DeserializableProperties` | Which properties the serializer can restore |
| `_private.KeptProperty` | `_private.StoredProperty` | A generated property storing a constructor argument |
| `TeventClassShapes.TheAnchorsText` | `TeventClassShapes.AnchorText` | Location and indentation for a nested declaration |
| `_private.TeventClassesForEveryInterfaceWithout` | `_private.MissingTeventClassesFixAllProvider` | Fix All for interfaces without a tevent class |
| `_private.TheTeventClassesToAdd` | `_private.TeventClassAddition` | The change that adds missing tevent classes |

- A **hierarchy root** has no domain base root. A **containing root** follows the nesting of one interface.
  The **most derived root** can be different from the root of the whole hierarchy.
- **Find a suppression** for a diagnostic. Check the **declaring class**, **containing interface** and
  **base interfaces**. An **interface chain** determines the generated classes, their **base constructor
  arguments** and their **stored properties**.
- A code fix inserts declarations at an **anchor** or generates a **new file**. The **target class**
  implements the interface identified by the diagnostic.

## Teventive specifications

The tests use **publication** for the act of publishing and **delivery** for what subscribers receive.
The namespace `Taggregates.HandingOut` becomes `Taggregates.TeventDelivery`.
An **unrouted component** exercises the missing route diagnostic. A **round-trip difference** records
state lost in a snapshot. A **consumer build** reports SDK warnings and tevent structure diagnostics.

| Previous type | Current type |
|---|---|
| `Declaring_tevent_routing.NoteWithoutARoutingOfItsOwn` | `Declaring_tevent_routing.NoteWithInheritedRouting` |
| `Declaring_tevent_routing.NoteThatForgetsItsComponent` | `Declaring_tevent_routing.NoteWithUnroutedComponent` |
| `Given_a_query_model_of_vocab_notes.VocabQueryModelThatForgetsItsComponent` | `Given_a_query_model_of_vocab_notes.VocabQueryModelWithUnroutedComponent` |
| `SharedTomponents.Given_an_order_whose_shipping_slot_is_handed_the_billing_slots_adopting_wrapper_tevent_implementation` | `SharedTomponents.Given_an_order_whose_shipping_slot_is_passed_the_billing_slots_adopting_wrapper_tevent_implementation` |
| `SharedTomponents.OrderWithItsShippingAddressInTheBillingSlot` | `SharedTomponents.OrderWithMisassignedShippingSlot` |
