# Examples, samples and specifications

[renaming-drive-examples-samples-tests](pow:04dba2159f67a6487099a8c0787cef41) follows the [term sheet](../term-sheet.md).

## Shared endpoint fixture

The **backend-only host** has no remote endpoint. A returning remote endpoint can have its
**tommand handler** or **tevent subscriptions** removed. A **remote successor** has its own identity.
The **handler thread gate** identifies the endpoint and the delivery guarantee.

| Previous type | Current type |
|---|---|
| `Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.MyExactlyOnceTommandHandledByTheRemoteEndpoint` | `Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler.RemoteExactlyOnceTommand` |

## Containers and transactions

The **matrix** selects the pluggable components. **Engine container shutdown** stops the engine
before disposing the container. A **prepare gate** blocks commit until the specification
allows commit or forces rollback.

| Previous type | Current type |
|---|---|
| `Wiring.ContainersComposingAnEngine` | `Wiring.EngineContainerShutdown` |
| `Transactions.ParticipantThatHoldsTheCommitAsItPrepares` | `Transactions.CommitBlockingPrepareParticipant` |

## Tessaging examples

The **desktop client** connects if the desktop is running. The application lists **away recipients**
by id to restore offline partitions. The **recorded tevent count** measures publications seen by
the account statistics handler.

| Previous type | Current type |
|---|---|
| `InOneProcess.ComposingFromAMethodExample` | `InOneProcess.HandlerRegistrationExample` |
| `OfflineOrderingPartitions.IRecipientsAway` | `OfflineOrderingPartitions.IAwayRecipients` |
| `OnOneMachine.DesktopProcessUpdatingItself` | `OnOneMachine.SelfUpdatingDesktopProcess` |
| `OnOneMachine.ToolThatTalksToTheDesktop` | `OnOneMachine.DesktopClientTool` |

## Account management

**Register a handler** for an email mapping update, account lookup or statistics update.
The password fixtures distinguish **leading whitespace** and **trailing whitespace**.
The validation tommands are local inputs to attribute validation.

| Previous type | Current type |
|---|---|
| `EmailAttributeTests.ATommand` | `EmailAttributeTests.EmailValidationTommand` |
| `EntityIdAttributeTests.ATommand` | `EntityIdAttributeTests.EntityIdValidationTommand` |

## Serialization, SQL and transaction isolation

An endpoint **rejects** an unknown input member. A tuery **result** can **preserve** extension data.
A **document database container** reads the stored value. A **delete commit gate** separates reads
before and after a deletion commits. The database pool overrides the **unreachable server connection string**.

## Single connection, schema creation and clock

The **writer** reports the stored dog's id to the sender. A **handling attempt** writes to all three
stores. A **connection release gate** controls the competing unit of work. The **expiration timeout**
bounds the wait for the subscription to expire. Each schema fixture identifies tommands by destination.

| Previous type | Current type |
|---|---|
| `An_exactly_once_handler_holding_its_claim.whose_tommand_the_other_endpoint_sends_and_whose_first_try_fails_after_keeping_them` | `An_exactly_once_handler_holding_its_claim.whose_tommand_the_other_endpoint_sends_and_whose_first_handling_attempt_fails_after_storing_them` |
| `An_exactly_once_handler_holding_its_claim.Keep` | `An_exactly_once_handler_holding_its_claim.StoreDogUserAndVocabTommand` |
| `An_exactly_once_handler_holding_its_claim.IKeeperTevent` | `An_exactly_once_handler_holding_its_claim.IWriterTevent` |
| `IKeeperTevent.Kept` | `IWriterTevent.Stored` |
| `An_exactly_once_handler_holding_its_claim.KeptTevent` | `An_exactly_once_handler_holding_its_claim.StoredTevent` |
| `An_exactly_once_handler_holding_its_claim.Keeper` | `An_exactly_once_handler_holding_its_claim.Writer` |
| `An_exactly_once_handler_holding_its_claim.JoiningTheDomainDatabaseWithTheMemoryImagesTables` | `An_exactly_once_handler_holding_its_claim.MemoryImageDomainDatabaseEnvironment` |
| `The_interner.RollBackTheUnitOfWorkException` | `The_interner.UnitOfWorkRollbackException` |
| `Given_two_exactly_once_endpoints_restarted_on_their_domain_databases.TommandToTheSecond` | `Given_two_exactly_once_endpoints_restarted_on_their_domain_databases.SecondEndpointTommand` |
| `Given_two_exactly_once_endpoints_restarted_on_their_domain_databases.ReplyToTheFirst` | `Given_two_exactly_once_endpoints_restarted_on_their_domain_databases.FirstEndpointReplyTommand` |
| `Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap.TommandToTheSecond` | `Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap.SecondEndpointTommand` |
| `Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap.ReplyToTheFirst` | `Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap.FirstEndpointReplyTommand` |

## Code policies

A **source member** is the member in which a call appears, even when the compiler emits it in
a generated method. The checks find **direct reader execution**, **synchronous waits** at risk
of missing cancellation, and calls replaced by `caf()`. The **thread pool** policy checks which specifications
hold every thread-pool thread in the `WithEveryThreadPoolThreadHeld` namespace.

| Previous type | Current type |
|---|---|
| `AwaitThroughCafPolicy.CodeThatCallsEachConfigureAwaitThatCafReplaces` | `AwaitThroughCafPolicy.ConfigureAwaitCallSamples` |
| `ReadersExecuteOnlyInTheReadingOperationPolicy.ExecutionOfAReader` | `DirectReaderExecutionPolicy.ReaderExecution` |
| `ReadersExecuteOnlyInTheReadingOperationPolicy.CodeThatExecutesEachKindOfReader` | `DirectReaderExecutionPolicy.ReaderExecutionSamples` |
| `CodePolicies.ReadersExecuteOnlyInTheReadingOperationPolicy` | `CodePolicies.DirectReaderExecutionPolicy` |
| `SynchronousWaitsThatMissCancellationsPolicy.CodeThatCallsEachWaitThatCanMissItsCancellation` | `SynchronousWaitCancellationPolicy.SynchronousWaitSamples` |
| `CodePolicies.SynchronousWaitsThatMissCancellationsPolicy` | `CodePolicies.SynchronousWaitCancellationPolicy` |

## Consumer builds

The **workspace** contains each consumer's files. **Metadata references** supply the assemblies
for compilation. An analyzer flags code and the IDE offers **code fixes** for that **flagged code**.
The **Fix All** action uses the analyzer diagnostics for the chosen scope.

| Previous type | Current type |
|---|---|
| `AnalyzerAssembly.LoaderOfThisProcess` | `AnalyzerAssembly.InProcessAnalyzerAssemblyLoader` |
| `ReferencedPackages.TheWarningsOfTheAnalyzers` | `ReferencedPackages.AnalyzerDiagnosticProvider` |

## Serialization benchmarks

Compare **private members** with **constructor parameters**. A **populated store** rewrites
its notes and a **fresh store** loads the same note files. Measure **processor time** for
the actual iterations and report **processor and JIT costs per container**.

| Previous type | Current type |
|---|---|
| `Benchmarks.ContainersComposingAnEngine` | `Benchmarks.EngineContainerShutdown` |
| `Serialization.KeptInPrivateMembers` | `Serialization.PrivateMemberNotes` |
| `Serialization.SnapshotSerializationThroughTheStoreBenchmarks` | `Serialization.MemoryImageStateStoreSnapshotSerializationBenchmarks` |

## Serialized data migration fixtures

Each **application build** uses its own clock and endpoints. The **build mapping context**
selects the version and excluded types. A **JSON read count** tracks deserialization of a
book's snapshot. All receipt members, tevent types and version mappings retain their spellings.

| Previous type | Current type |
|---|---|
| `TestInfrastructure.CurrentTestsSqlLayers` | `TestInfrastructure.MatrixSqlLayers` |
| `TheBuilds.BuildBeingMapped` | `ApplicationBuilds.BuildMappingContext` |
| `TheStoredTypes.TheBuilds` | `TheStoredTypes.ApplicationBuilds` |

## Throughput

**Minimum tessages per second** and **target duration** determine the timed count per pair.
An **unordered handler** can process a backlog concurrently. For order per key, count
**out-of-order tevents** against the last handled number for each key. The serialized
sequence number and handler delay retain their existing spellings.

## Scratch pad

The draft policies distinguish **sequential** and **parallel** handling from **exclusive**
access to a handler or taggregate. The testing draft uses a **completion gate**.

| Previous type | Current type |
|---|---|
| `PolicyBased.OneOperationOnAnTaggregateAtATime` | `PolicyBased.SerializedTaggregateAccess` |
| `PolicyBased.OneHandlerAtATimePerTessage` | `PolicyBased.SequentialHandlersPerTessage` |
| `PolicyBased.OneTessageAtATime` | `PolicyBased.SequentialTessageHandling` |
| `PolicyBased.MultipleTessagesAtATime` | `PolicyBased.ParallelTessageHandling` |
| `Policyv2.ModifyTheDefaults` | `Policyv2.HandlerPolicyOverrides` |
| `Policyv2.PausingAllOtherHandlers` | `Policyv2.ExclusiveHandlerExecution` |
| `Policyv2.PuttingItAllTogether` | `Policyv2.CombinedHandlerPolicies` |
| `Policyv2.ExtractEmailFromEmailUpdatedTevent` | `Policyv2.EmailUpdatedTeventAddressExtractor` |
| `v02.ReUsableTaggregateComponentsInInheritableTaggregates` | `v02.ReusableComponentsInTaggregateHierarchies` |

## Synchronous calls while every thread-pool thread is held

The fixtures identify the **synchronous operation** and its result. A **loopback** call
runs against the caller's own endpoint. A dedicated thread handles cancellation.
A **schema creation timeout** covers the first use of a database. The TCP fixtures
reset pending connections before the listener can accept them.

| Previous type | Current type |
|---|---|
| `WithEveryThreadPoolThreadHeld.ConnectionsResetWhileWaitingToBeAccepted` | `WithEveryThreadPoolThreadHeld.TcpConnectionResetsBeforeAccept` |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint.Answer` | `The_remotable_typermedia_navigator_calling_its_own_endpoint.LoopbackResult` |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint.TueryItServes` | `The_remotable_typermedia_navigator_calling_its_own_endpoint.LoopbackTuery` |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint.TueryWhoseHandlerWaitsForItsCallToEnd` | `The_remotable_typermedia_navigator_calling_its_own_endpoint.WaitForCallCancellationTuery` |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint.TommandWithAResultItServes` | `The_remotable_typermedia_navigator_calling_its_own_endpoint.LoopbackResultTommand` |
| `The_remotable_typermedia_navigator_calling_its_own_endpoint.TommandWithoutAResultItServes` | `The_remotable_typermedia_navigator_calling_its_own_endpoint.LoopbackVoidTommand` |

## Tevent nesting examples

The **containing class** and the **nested non-tevent interface** identify the two
nesting errors. The correction makes the nested interface a tevent interface.

| Previous type | Current type |
|---|---|
| `TeventNesting.NestingInAClass` | `TeventNesting.TeventNestedInClass` |
| `TeventNesting.NestingANonTevent` | `TeventNesting.NestedNonTeventInterface` |
| `TeventNesting.NestingANonTeventMadeALevel` | `TeventNesting.NestedTeventInterface` |

## Taggregate tevent structure examples

The **containing interface** is the parent of the nested interface. Examples distinguish
missing inheritance from a missing class, an unrelated hierarchy and a property the
serializer cannot restore. Each diagnostic still includes its original region.

| Previous type | Current type |
|---|---|
| `TeventStructure.TwoRoots` | `TeventStructure.MultipleTeventRoots` |
| `TeventStructure.ExtendingALevelFromOutside` | `TeventStructure.UnnestedDerivedTeventInterface` |
| `ExtendingALevelFromOutside.IRenamedByAnAdministrator` | `UnnestedDerivedTeventInterface.IRenamedByAdministrator` |
| `TeventStructure.ANestedTeventInterfaceThatDoesNotImplementWhatItIsNestedIn` | `TeventStructure.NestedTeventInterfaceNotImplementingParent` |
| `TeventStructure.ANestedTeventInterfaceThatImplementsWhatItIsNestedIn` | `TeventStructure.NestedTeventInterfaceImplementingParent` |
| `TeventStructure.AFlatHierarchy` | `TeventStructure.FlatTeventHierarchy` |
| `TeventStructure.ExtendingAnotherTaggregatesHierarchy` | `TeventStructure.UnrelatedTaggregateTeventInheritance` |
| `TeventStructure.ATeventOfNoTeventClass` | `TeventStructure.TeventOutsideClassHierarchy` |
| `ATeventOfNoTeventClass.RenamedForATest` | `TeventOutsideClassHierarchy.RenamedTestDouble` |
| `TeventStructure.NotExactlyOneTeventInterface` | `TeventStructure.InvalidTeventInterfaceCount` |
| `NotExactlyOneTeventInterface.RenamedByAnAdministrator` | `InvalidTeventInterfaceCount.RenamedByAdministrator` |
| `TeventStructure.ATeventInterfaceThatDoesNotExtendTheBaseClasses` | `TeventStructure.IncompatibleBaseTeventInterface` |
| `TeventStructure.ATeventInterfaceWithNoClass` | `TeventStructure.MissingTeventClass` |
| `TeventStructure.ATeventInterfaceWithTheClassTheCodeFixAdds` | `TeventStructure.GeneratedTeventClass` |
| `TeventStructure.APropertyThatIsNotReadBack` | `TeventStructure.NonDeserializableProperty` |
| `TeventStructure.PublishingFromOutside` | `TeventStructure.ExternalTaggregateTeventPublication` |
| `TeventStructure.ATeventOfItsOwn` | `TeventStructure.IndependentTeventHierarchy` |

## Taggregate declarations and subscriptions

The email examples progress from **no email** to **separate email properties** and a
**shared email property**. The subscription examples distinguish **flat** and **nested**
tevent interfaces. The list price example registers a handler for a price change.

| Previous type | Current type |
|---|---|
| `Introduction.HideThisStuff` | `Introduction.TeventInterfaceDeclarations` |
| `Taggregates.NoCollision` | `Taggregates.UserTeventsWithoutEmail` |
| `Taggregates.NoCollision1` | `Taggregates.SeparateEmailProperties` |
| `Taggregates.NoCollision2` | `Taggregates.SharedEmailProperty` |
| `Taggregates.WritingATaggregate` | `Taggregates.TaggregateDeclaration` |
| `Taggregates.NoCollision3` | `Taggregates.TeventNaming` |
| `NoCollision3.Unhelpful` | `TeventNaming.TeventSubscriptionExamples` |

Memory image state stores with storage **in files** or **in tables** use the same registration
and email update examples. The **consistent read** pairs the user's email with all matching
user ids. The table operation deletes rows of the retired class.
