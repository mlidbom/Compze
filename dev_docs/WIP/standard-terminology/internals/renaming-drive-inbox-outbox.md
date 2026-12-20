# Inbox, outbox and handling order terminology

The internal terms for [renaming-drive-inbox-outbox](pow:5f6b480ff0ab039e77acccbd2fc52728)
follow the [term sheet](../term-sheet.md).

## Outbox

| Before | After | Meaning |
|---|---|---|
| `Outbox.Forgetting` | `Outbox.Cleanup` | The outbox cleanup worker. Delivery streams request cleanup after recording receipt. |
| `Outbox.SavesOfAUnitOfWork` | `Outbox.UnitOfWorkBatch` | A batch of pending writes for one transaction, in publication and send order. |
| `Outbox.Save` | `Outbox.PendingWrite` | The wire representation and the receivers bound at send or publication time. |

- **Cleanup pass** groups acknowledgements by receiver. Cleanup deletes received tessages except required predecessors.
  The dedicated thread is `OutboxCleanup`. A full batch schedules the receiver for the next pass.
- **Numbering round** assigns sequence numbers to committed tessages in write order. A commit or a new stream requests
  a round. A pending round counts as work in flight.
- **Known peer** is a peer discovered through an advertisement. A removed subscription strands undelivered tevents,
  and a removed handler strands unsupported tommands.

## Best-effort delivery and commit order

| Before | After | Meaning |
|---|---|---|
| `CommitOrder.QueueInCommitOrder` | `CommitOrder.CommitOrderedQueue` | A pending position blocks delivery of later items until commit or withdrawal. |
| `QueueInCommitOrder.Place` | `CommitOrderedQueue.Position` | Identifies the items enqueued together during transaction preparation. |
| `CommitOrder.PublicationsInCommitOrder` | `CommitOrder.CommitOrderedPublications` | Transaction participant that enqueues publications during prepare. |
| `BestEffortTeventDeliveryLeg.PublicationsOfAUnitOfWork` | `BestEffortTeventDeliveryLeg.UnitOfWorkBatch` | All best-effort publications of one transaction. |
| `Given_a_best_effort_publication.DiscoverThrough` | `Given_a_best_effort_publication.ControlledDiscoveryEnvironment` | Discovery controlled by a specification. |
| `Given_a_best_effort_publication.RollBackThePublications` | `Given_a_best_effort_publication.PublicationRollbackException` | Forces a rollback. |
| `Given_a_subscriber_that_reads_a_baseline.RollBackThePublication` | `Given_a_subscriber_that_reads_a_baseline.PublicationRollbackException` | Forces a rollback. |
| `Handover.When_an_older_instance_of_a_publisher_first_meets_the_subscriber_after_a_newer_instance` | `Handover.When_an_older_instance_of_a_publisher_first_discovers_the_subscriber_after_a_newer_instance` | Discovery order can differ from startup order. |

- A **reservation** reserves capacity at publication. A **position** establishes order at prepare.
- With **offline queueing disabled**, a peer receives tevents only while its delivery stream is attached.
- A **handover timeout** limits the wait for the previous publisher instance's final tevent.
  A **reply** from a subscriber confirms receipt. A tuery returns a **result**.

## At-least-once tommands

| Before | After | Meaning |
|---|---|---|
| `AtLeastOnce.TommandTryLifetime` | `AtLeastOnce.TommandHandlingAttemptLifetime` | Times one invocation and determines whether completion, timeout or endpoint stop occurred first. |
| `AtLeastOnce.NonTransactionalTommandItCannotDeserialize` | `AtLeastOnce.NonTransactionalTommandDeserializationFailure` | Records a failed handling attempt and marks the tommand failed or schedules a retry. |
| `AtLeastOnce.TommandResultToCommit` | `AtLeastOnce.PendingTommandResult` | Preserves the original payloads across completion retries. |
| `AtLeastOnce.TommandRunnerLockDomainOfEarlierVersions` | `AtLeastOnce.LegacyTommandRunnerLockDomain` | Reads the lock domain used before 0.40.0-alpha. |
| `AtLeastOnce.When_three_tries_share_two_database_connections` | `AtLeastOnce.When_three_handling_attempts_share_two_database_connections` | Two handling attempts finish while a third holds a connection. |
| `When_a_tommand_has_a_nontransactional_handler.LoseCompletionReplyOnDisposal` | `When_a_tommand_has_a_nontransactional_handler.CompletionReplyLossOnDisposal` | Simulates losing the reply to a committed result. |
| `When_running_a_bound_tommand_method.LoseCommitReply` | `When_running_a_bound_tommand_method.CommitReplyLoss` | Simulates losing a commit reply. |

- A **handling attempt** runs under a **handling attempt timeout**. A registration limits concurrent handling attempts.
- A **permanent failure** cannot be resolved by retrying the same input on the same deployment.
- The SQL columns for `AtLeastOnce.AttemptState` and `AtLeastOnce.TommandRunnerOwnershipState` and the lock files retain their stored spellings.
  The serialized specification property `OutsideStep.NoEndpointCanDeserializeIt` also retains its spelling.

## Inbox and handling order

| Before | After | Meaning |
|---|---|---|
| `Inbox.PlaceInTheHandlingOrder` | `Inbox.HandlingOrderScope` | Unordered, endpoint-wide or partitioned handling. |
| `Inbox.PlacesInTheHandlingOrder` | `Inbox.HandlingOrderBlockers` | Counts ordering dependencies that block dispatch. |
| `Coordinator.Line` | `Coordinator.ReadyQueue` | Selects the earliest entry eligible for dispatch. |
| `Line.Waiting` | `ReadyQueue.QueueEntry` | A tessage and its queue position. |
| `Line.KeptTessages` | `ReadyQueue.OfflinePartitionQueue` | Holds unhandled tessages until the partition comes online. |
| `Line.HeadsOfTheOrderingPartitionsAtRest` | `ReadyQueue.UnblockedPartitionHeads` | The first waiting entry in each partition free of an executing blocker. |
| `Coordinator.WorkAwaitingItsTime` | `Coordinator.DelayedWorkQueue` | Schedules work by earliest handling time. |
| `Coordinator.TriesOfAKind` | `Coordinator.HandlingAttemptCapacity` | Limits concurrent handling attempts, with priority for due retries. |
| `Coordinator.NonThreadsafeImplementation` | `Coordinator.CoordinatorState` | State protected by the coordinator lock. |
| `NonThreadsafeImplementation.WhatItDoes` | `CoordinatorState.ExecutionState` | Handling, waiting for retry or retry due. |
| `NonThreadsafeImplementation.AdmissionOfTessagesSentToItself` | `CoordinatorState.SelfSendAdmissionState` | Whether the inbox accepts self-sends. |
| `Coordinator.AdmissionOfATessageSentToItself` | `Coordinator.SelfSendAdmission` | A self-sent tessage pending completion of the sender transaction. |
| `Inbox.AdmissionsOfAUnitOfWork` | `Inbox.UnitOfWorkBatch` | A transaction's self-sends in send order. |
| `Inbox.HandlingFailuresSoFar` | `Inbox.HandlingFailureHistory` | Failed handling attempt count and failing duration. |
| `Inbox.RegistrationOfArrivingTessages` | `Inbox.IncomingTessageRegistration` | Registers consecutive deliveries from one sender. |
| `RegistrationOfArrivingTessages.RegistrationTogether` | `IncomingTessageRegistration.BatchRegistration` | Newly admitted tessages or the sequence number at rejection. |
| `RegistrationOfArrivingTessages.TurnsOfTheSenders` | `IncomingTessageRegistration.SenderRegistrations` | Serializes registration per sender. |
| `Inbox.RepublishingOfTheTessagesMarkedFailed` | `Inbox.FailureNotificationRepublisher` | Republishes failure notifications at startup. |
| `RepublishingOfTheTessagesMarkedFailed.NonThreadsafeState` | `FailureNotificationRepublisher.RepublisherState` | Tracks whether republishing is running. |
| `Inbox.TessageRefusedByTheInboxException` | `Inbox.TessageRejectedByInboxException` | Rejection before registration. |
| `Inbox.TessageRefusedAwaitingItsPredecessorException` | `Inbox.TessageRejectedAwaitingPredecessorException` | Rejection due to the sequence of admissions. |
| `Inbox.TessageRefusedAfterAFailedRegistrationException` | `Inbox.TessageRejectedAfterFailedRegistrationException` | Rejection while stopping after registration failed. |

- A **queue position** identifies when a tessage entered the ready queue. **Handling order** determines which
  earlier tessages block it. A partitioner can return null, leaving the default ordering scope in effect.
- **Admission** stores a first delivery. **Registration** includes admission and enqueueing for observation and handling.
- An **offline partition** holds unhandled tessages outside the ready queue. Its interrupted execution resumes first.
- The transport reports exception types as diagnostics. Rejection outcomes and sequence numbers are unchanged.

## SQL layers

| Before | After | Meaning |
|---|---|---|
| `ITessagingSqlLayer.UnHandledTessage` | `ITessagingSqlLayer.UnhandledTessage` | Admitted tessage returned for recovery or retry. |
| `ITessagingSqlLayer.ProcessLockAskingTake` | `ITessagingSqlLayer.ProcessLockHandoverResult` | Process lock handle or duration of an unsuccessful handover request. |
| `EndpointTessagesMigration.EndpointInTheDatabase` | `EndpointTessagesMigration.CatalogEndpoint` | Catalog entry with its table set. |
| `EndpointTessagesMigration.StoredTessagesOfATable` | `EndpointTessagesMigration.TableTessageTypes` | Types stored in an inbox or outbox table. |
| `EndpointTessagesMigration.TessageRewriting` | `EndpointTessagesMigration.TessageRewriter` | Rewrites and verifies stored payloads during migration. |

- A **self-send stream** orders the tessages an endpoint sends itself.
- The **stream floor** is the last received position before the first unreceived one. Outbox cleanup deletes
  eligible received rows below the floor. The **upper bound** limits numbering to rows visible to the current round.
- **Failed handling attempts** and **failing duration** describe the recovery state. The SQL column remains
  `FailingTimeMilliseconds`. SQL Server admission batches still use `TessageId`, `TypeId`, `SequenceNumber` and `Body`.
- A **handover request** has a requester, a process lock holder, a timeout and a request duration.

## Internal delivery specifications

Discovery establishes a known peer. The connection can still be pending. Waiting for no tessages in flight
includes the interval between discovery of a subscriber and installation of its connection. A rejected
delivery remains eligible for redelivery. Specification tessages retain their mapped type IDs.

| Before | After |
|---|---|
| `Given_a_domain_database_remembering_a_crashed_processes_catalog_entry.RebornEndpointDeclaration` | `Given_a_domain_database_storing_a_crashed_process_catalog_entry.RestartedEndpointDeclaration` |
| `Given_a_domain_database_remembering_an_admitted_but_unhandled_inbox_tessage.RebornEndpointDeclaration` | `Given_a_domain_database_storing_an_admitted_but_unhandled_inbox_tessage.RestartedEndpointDeclaration` |
| `InternalSpecifications.MyExactlyOnceTommandAdmittedBeforeTheCrash` | `InternalSpecifications.PreCrashTommand` |
| `InternalSpecifications.MyExactlyOnceTommandWhoseHandlerKeepsFailing` | `InternalSpecifications.PersistentlyFailingTommand` |
| `Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it.HoldOfThePublishersRouterUntilTheInstall` | `Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it.PublisherRouterInstallationGate` |
| `InternalSpecifications.MyExactlyOnceTommandItsSenderHasNotMarkedAsReceived` | `InternalSpecifications.UnacknowledgedTommand` |
| `InternalSpecifications.MyExactlyOnceTommandWhoseAdmissionIsTheOpenTransactionsWrite` | `InternalSpecifications.OpenTransactionTommand` |
| `When_a_sender_delivers_a_tessage_again_while_the_inbox_registers_its_first_delivery.StorageHoldingTheFirstDeliveryWhereItsAdmissionHasCommitted` | `When_a_sender_delivers_a_tessage_again_while_the_inbox_registers_its_first_delivery.FirstDeliveryCommitGateStorage` |
| `When_forced_stop_races_an_inbox_failure.FailureWhoseMessageWaits` | `When_forced_stop_races_an_inbox_failure.BlockingMessageException` |
| `When_the_pump_of_a_tevent_observers_queue_fails.TrackerThatThrowsOnTheFirstObservationDispatched` | `When_the_pump_of_a_tevent_observers_queue_fails.FirstObservationFailureTracker` |
| `InternalSpecifications.TueryAnswer` | `InternalSpecifications.TueryResult` |
| `InternalSpecifications.TueryOnlyADownPeerServes` | `InternalSpecifications.DisconnectedPeerTuery` |
| `InternalSpecifications.MyAtLeastOnceTommandHandledOutsideTheDatabase` | `InternalSpecifications.NonTransactionalTommand` |
| `InternalSpecifications.MyExactlyOnceTommandSentInOrder` | `InternalSpecifications.OrderedTommand` |
| `InternalSpecifications.IMyExactlyOnceTeventPublishedInOrder` | `InternalSpecifications.IOrderedTevent` |
| `InternalSpecifications.MyExactlyOnceTeventPublishedInOrder` | `InternalSpecifications.OrderedTevent` |
| `InternalSpecifications.MyExactlyOnceTommandWithAText` | `InternalSpecifications.TextTommand` |
| `InternalSpecifications.EnvironmentParticipatingInTheSpecificationsRegistry` | `InternalSpecifications.SpecificationRegistryEnvironment` |
| `FramedConnections.TcpConnectionClosedAsAReadBegins` | `FramedConnections.CloseOnReadTcpConnection` |
| `FramedConnections.TcpListenerClosingItsFirstConnectionAsAReadBegins` | `FramedConnections.FirstConnectionCloseOnReadListener` |
| `FramedConnections.When_an_endpoint_serving_over_TCP_closes_a_superseded_connection_as_a_read_on_it_begins` | `FramedConnections.When_an_endpoint_serving_over_TCP_closes_a_superseded_connection_as_a_read_on_it_starts` |
| `InternalSpecifications.Given_a_distributed_tessaging_endpoint_requiring_a_peer_it_has_never_met` | `InternalSpecifications.Given_a_distributed_tessaging_endpoint_requiring_a_peer_it_has_never_discovered` |
| `InternalSpecifications.Given_a_domain_database_remembering_a_crashed_processes_catalog_entry` | `InternalSpecifications.Given_a_domain_database_storing_a_crashed_process_catalog_entry` |
| `InternalSpecifications.Given_a_domain_database_remembering_an_admitted_but_unhandled_inbox_tessage` | `InternalSpecifications.Given_a_domain_database_storing_an_admitted_but_unhandled_inbox_tessage` |
| `InternalSpecifications.Given_a_domain_database_remembering_an_inbox_tessage_retried_until_its_retry_policy_gave_up` | `InternalSpecifications.Given_a_domain_database_storing_an_inbox_tessage_retried_until_its_retry_policy_gave_up` |
| `InternalSpecifications.Given_a_met_distributed_tessaging_subscriber_that_goes_down` | `InternalSpecifications.Given_a_discovered_distributed_tessaging_subscriber_that_goes_down` |
| `InternalSpecifications.Given_a_met_distributed_tessaging_subscriber_the_publisher_does_not_queue_tevents_for` | `InternalSpecifications.Given_a_discovered_distributed_tessaging_subscriber_the_publisher_does_not_queue_tevents_for` |
| `InternalSpecifications.Given_a_publisher_that_has_met_a_subscriber_and_not_yet_installed_its_connection_to_it` | `InternalSpecifications.Given_a_publisher_that_has_discovered_a_subscriber_and_not_yet_installed_its_connection_to_it` |
| `InternalSpecifications.Given_an_endpoint_navigating_a_typermedia_type_only_a_remembered_down_peer_serves` | `InternalSpecifications.Given_an_endpoint_navigating_a_typermedia_type_only_a_known_down_peer_serves` |

## Exactly-once specifications

A **handling attempt** starts when the receiver invokes a handler. The receiver can retry after a failed attempt.
A lost **acknowledgement** can trigger redelivery even after a successful handling transaction.
The receiver uses the declared predecessor and the admission high-water mark to distinguish a replay from a gap.

| Before | After |
|---|---|
| `ExactlyOnceSenderAndReceiverSpecification.HandlerTry` | `ExactlyOnceSenderAndReceiverSpecification.HandlingAttempt` |
| `Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails.that_fails_its_first_three_tries_with_the_default_retry_policy` | `Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails.that_fails_its_first_three_handling_attempts_with_the_default_retry_policy` |
| `Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails.that_fails_its_first_four_tries_with_a_retry_policy_that_retries_forever` | `Given_two_exactly_once_tommands_sent_in_order_whose_first_tommands_handler_fails.that_fails_its_first_four_handling_attempts_with_a_retry_policy_that_retries_forever` |
| `When_a_receiver_that_admitted_a_tevent_whose_answer_was_lost_returns_no_longer_subscribing_to_it.TheReceiver` | `When_a_receiver_that_admitted_a_tevent_whose_reply_was_lost_returns_no_longer_subscribing_to_it.ReceiverDeclaration` |
| `When_a_receiver_that_admitted_a_tevent_whose_answer_was_lost_returns_no_longer_subscribing_to_it.TheReceiverBeforeItsRedeploy` | `When_a_receiver_that_admitted_a_tevent_whose_reply_was_lost_returns_no_longer_subscribing_to_it.SubscribedReceiver` |
| `When_a_receiver_that_admitted_a_tevent_whose_answer_was_lost_returns_no_longer_subscribing_to_it.TheReceiverRedeployedNoLongerSubscribingToTheTevent` | `When_a_receiver_that_admitted_a_tevent_whose_reply_was_lost_returns_no_longer_subscribing_to_it.UnsubscribedReceiver` |
| `When_a_sender_starts_with_a_waiting_tevent_it_cannot_deserialize.TheReceiver` | `When_a_sender_starts_with_a_waiting_tevent_it_cannot_deserialize.ReceiverDeclaration` |
| `ExactlyOnce.Given_an_exactly_once_tommand_waiting_to_be_tried_again_when_its_receiver_stops` | `ExactlyOnce.Given_an_exactly_once_tommand_waiting_to_be_retried_when_its_receiver_stops` |
| `ExactlyOnce.When_a_receiver_that_admitted_a_tevent_whose_answer_was_lost_returns_no_longer_subscribing_to_it` | `ExactlyOnce.When_a_receiver_that_admitted_a_tevent_whose_reply_was_lost_returns_no_longer_subscribing_to_it` |

## Publication and retry policy

| Before | After | Meaning |
|---|---|---|
| `_private.PublishingFromOutsideATaggregate` | `_private.TaggregateTeventPublicationGuard` | Rejects taggregate tevents published outside the taggregate. |

- A **handler availability timeout** bounds waiting for a suitable peer. The **handler map** determines local dispatch.
- The **retry schedule** counts consecutive failures and returns the retry delay. A **failing duration** includes the
  failed handling attempts and their retry delays.
- After 0.89.0-alpha moved state into columns, `AttemptState.FailingTime` became `AttemptState.FailingDuration`.
  `Phase.Began` became `Phase.Started` with its existing value 0. The remaining phases still use 1 and 2.
- An **unqueued peer** is one for which offline queueing is disabled, following `EndpointDeclaration.UnqueuedPeers`.
