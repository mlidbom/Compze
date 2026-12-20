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

## Utility, sample and migration specifications

- A blocked caller waits for **lock release**. A **completion gate** records work finishing, and a
  **timeout** bounds a wait. **Failure reporting** distinguishes the first failure from recovery.
- **Check samples**, **read a sample**, and **update a sample** refer to the serialization fixtures.
  The store **persists** the class whose samples are being checked.
- The migration fixtures distinguish a **rejection** from a **failed handling attempt**.
  The namespace `Specifications.Refusals` becomes `Specifications.Rejections`.
  The stored receipt keys `Kept`, `WhyRefused` and `RefusalReason` remain part of the migration data.

| Previous type | Current type |
|---|---|
| `WithEveryThreadPoolThreadHeld.ABlockedCaller` | `WithEveryThreadPoolThreadHeld.BlockedCaller` |
| `When_poll_awaiting_a_condition.StateArrivingAfterSomeEvaluations` | `When_poll_awaiting_a_condition.DelayedState` |
| `Specifications.When_a_class_the_stores_keep_has_no_value_listed` | `Specifications.When_a_class_the_stores_persist_has_no_value_listed` |
| `TestInfrastructure.TheApplicationsEnvironment` | `TestInfrastructure.ApplicationEnvironment` |
| `TestInfrastructure.TheApplication` | `TestInfrastructure.MigrationTestApplication` |
| `TestInfrastructure.AnApplicationsDomainDatabase` | `TestInfrastructure.ApplicationDomainDatabase` |
| `Given_a_tevent_store_whose_build_of_version_0_persisted_a_tevent_migration.ReplacingEachNotedReceiptWithAnAddedOne` | `Given_a_tevent_store_whose_build_of_version_0_persisted_a_tevent_migration.NotedToAddedReceiptMigration` |
| `Endpoints.An_application_migrated_after_its_build_of_version_0_stored_tessages_waiting_everywhere` | `Endpoints.An_application_migrated_after_its_build_of_version_0_queued_and_scheduled_tessages` |

## Store specifications

- A typed lookup reports a **class mismatch**. A lookup for update can encounter a **contended lock**.
  Each asynchronous wait has a **completion outcome** and a **completion timeout**.
- A store **persists** its taggregates and **retains** a deleted taggregate's history.
  A memory image state store with storage in files has a **metadata folder**.
- The **stored value** of an email change is read back through the tevent store.
  The serialized tevent classes and their constructor parameters retain their original spellings.

| Previous type | Current type |
|---|---|
| `Given_a_tevent_store_and_a_memory_image_state_store.WhatLookingUpBothAsAnotherClassFound` | `Given_a_tevent_store_and_a_memory_image_state_store.ClassMismatchLookupResults` |
| `Given_a_tevent_store_and_a_memory_image_state_store_kept_in_files.ParticipantThatReadsAHistoryAtItsPrepare` | `Given_a_tevent_store_and_a_memory_image_state_store_stored_in_files.HistoryReadingPrepareParticipant` |
| `AutoGenerated.When_asked_for_a_query_model_by_key` | `AutoGenerated.When_retrieving_a_query_model_by_key` |
| `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_looks_both_up_for_update_asynchronously_as_another_class_their_stores_keep` | `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_looks_both_up_for_update_asynchronously_as_another_class_their_stores_persist` |
| `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_gets_both_for_update_asynchronously_and_then_looks_them_up_for_update_asynchronously_as_another_class_their_stores_keep` | `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_gets_both_for_update_asynchronously_and_then_looks_them_up_for_update_asynchronously_as_another_class_their_stores_persist` |
| `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_looks_both_up_as_another_class_their_stores_keep` | `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_looks_both_up_as_another_class_their_stores_persist` |
| `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_gets_both_for_update_and_then_looks_them_up_as_another_class_their_stores_keep` | `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_gets_both_for_update_and_then_looks_them_up_as_another_class_their_stores_persist` |
| `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_registers_another_user_deletes_the_first_and_asks_for_every_user` | `after_one_unit_of_work_adds_a_user_and_a_vocab.and_a_second_unit_of_work_registers_another_user_deletes_the_first_and_retrieves_every_user` |
| `TaggregateStores.Given_a_tevent_store_and_a_memory_image_state_store_kept_in_files` | `TaggregateStores.Given_a_tevent_store_and_a_memory_image_state_store_stored_in_files` |
| `TeventStore.Given_a_tevent_store_keeping_a_taggregate_class_with_no_type_mapping` | `TeventStore.Given_a_tevent_store_persisting_a_taggregate_class_with_no_type_mapping` |
| `When_a_users_email_change_is_read_back_from_the_tevent_stores_database.kept_in_a_property_with_a_private_setter` | `When_a_users_email_change_is_read_back_from_the_tevent_stores_database.stored_in_a_property_with_a_private_setter` |
| `When_a_users_email_change_is_read_back_from_the_tevent_stores_database.kept_in_a_get_only_property_set_by_a_constructor_parameter_of_its_name` | `When_a_users_email_change_is_read_back_from_the_tevent_stores_database.stored_in_a_get_only_property_set_by_a_constructor_parameter_of_its_name` |
| `When_a_users_email_change_is_read_back_from_the_tevent_stores_database.kept_in_a_get_only_property_set_by_a_constructor_parameter_of_another_name` | `When_a_users_email_change_is_read_back_from_the_tevent_stores_database.stored_in_a_get_only_property_set_by_a_constructor_parameter_of_another_name` |
| `When_a_users_email_change_is_read_back_from_the_tevent_stores_database.kept_in_a_get_only_property_of_a_class_with_a_private_parameterless_constructor` | `When_a_users_email_change_is_read_back_from_the_tevent_stores_database.stored_in_a_get_only_property_of_a_class_with_a_private_parameterless_constructor` |

## DocumentDb and absence of a value

**Prepare the next batch** for migration and **rewrite documents** using the stored type id.
A **document key mutation** appends result queries and reads the affected row count and stored ids.
`Option.IsNoneType` identifies the absence of a value when comparing stored JSON.

| Previous type | Current type |
|---|---|
| `DocumentTableMigration.DocumentRewriting` | `DocumentTableMigration.DocumentRewriter` |
| `DocumentTableMigration.NothingHeld` | `DocumentTableMigration.NoOpStoreLock` |
| `_private.EnlistInAmbientTransactionUsageGuard` | `_private.AmbientTransactionEnlistmentGuard` |

## SystemBX and testing

- Each execution flow has a **current hold**. On **lock release**, exceptions awaiting the lock holder's
  stack trace receive it. A **stack trace fetch timeout** bounds the wait.
- A **failure run** records distinct consecutive failures until recovery. The callbacks **report failure**
  and **report recovery**.
- A performance test runs **attempts under a process lock**. A **machine-adjusted limit** determines
  success. A **retry delay** separates attempts. The lock file path remains unchanged.

| Previous type | Current type |
|---|---|
| `_private.RunOfFailures` | `_private.FailureRun` |
| `TimeAssertion.TimingsExceededTheLimitsException` | `TimeAssertion.TimingLimitExceededException` |

## Serialization testing

- A sample's **coverage key** combines its kind, stored identity and JSON shape. The **coverage hash**
  contributes to the file path. Neither the calculation nor the sample format changes.
- The **build data versions** determine which stored versions can be read. **Store serializers** write
  current values. A **versioned reader** reads values as stored at a given set of versions.
- **Report findings** for unlisted classes, unsupported versions, read failures, missing sample values,
  round-trip losses and newly stored samples.

| Previous type | Current type |
|---|---|
| `_private.TheSamplesFolder` | `_private.SampleFolder` |
| `_private.TheBuildsVersions` | `_private.BuildDataVersions` |
| `StoredValues.ReadingAtVersions` | `StoredValues.VersionedReader` |
| `StoredValues.TheStoresSerializers` | `StoredValues.StoreSerializers` |

## Store lookup and migration details

- **Found**, **not found** and **class mismatch** are the typed lookup outcomes. A mismatched lookup
  includes the actual class when the store can identify it.
- **Complete a taggregate history** by applying the final migration step. Distinguish superseded original
  tevents from superseded refactoring rows.

A **loaded document** is tracked for insertion, removal or update. Sample checks distinguish an
assembly's **stored version** from the full set of **stored versions** and identify **covered shapes**.
