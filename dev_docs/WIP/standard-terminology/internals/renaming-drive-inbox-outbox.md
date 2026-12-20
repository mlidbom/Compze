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

## Tessage bus specifications

A **handling attempt** occupies capacity only while running. **Ordered** tessages can block subsequent
handling across a retry delay. **Unordered** tessages can reenter the ready queue when the retry is due.
A **blocked handler** waits on a gate controlled by the specification. A **transaction timeout**
applies to the transaction of one handling attempt.

### Handling order and offline partitions

| Before | After |
|---|---|
| `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommand_with_a_key_waits_to_be_tried_again` | `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommand_with_a_key_waits_to_be_retried` |
| `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommand_with_no_key_waits_to_be_tried_again` | `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommand_with_no_key_waits_to_be_retried` |
| `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommands_first_try_fails_and_a_tommand_of_its_key_and_one_of_another_key_are_sent_after_it` | `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommands_first_handling_attempt_fails_and_a_tommand_of_its_key_and_one_of_another_key_are_sent_after_it` |
| `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommands_try_runs_with_a_step_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again` | `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommands_handling_attempt_runs_with_a_step_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again` |
| `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommands_first_try_fails_with_a_tommand_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again` | `Given_an_endpoint_that_partitions_its_handling_order_by_key_and_runs_at_least_once_tommands.when_a_tommands_first_handling_attempt_fails_with_a_tommand_of_its_key_behind_it_and_the_endpoint_stops_and_starts_again` |
| `Given_an_endpoint_that_takes_ordering_partitions_offline.when_a_partitions_step_is_tried_with_steps_of_it_behind_it_as_it_goes_offline_and_more_are_sent` | `Given_an_endpoint_that_takes_ordering_partitions_offline.when_a_partitions_step_is_being_handled_with_steps_of_it_behind_it_as_it_goes_offline_and_more_are_sent` |
| `Given_an_endpoint_that_takes_ordering_partitions_offline.when_a_partitions_step_is_tried_as_it_goes_offline_and_the_try_fails` | `Given_an_endpoint_that_takes_ordering_partitions_offline.when_a_partitions_step_is_being_handled_as_it_goes_offline_and_the_handling_attempt_fails` |
| `Given_an_endpoint_that_takes_ordering_partitions_offline.when_a_partitions_step_has_failed_three_tries_as_the_partition_goes_offline` | `Given_an_endpoint_that_takes_ordering_partitions_offline.when_a_partitions_step_has_failed_three_handling_attempts_as_the_partition_goes_offline` |
| `Given_an_endpoint_that_takes_ordering_partitions_offline.when_a_partitions_tommand_waits_to_be_tried_again_as_the_partition_goes_offline` | `Given_an_endpoint_that_takes_ordering_partitions_offline.when_a_partitions_tommand_waits_to_be_retried_as_the_partition_goes_offline` |
| `Given_an_endpoint_that_takes_ordering_partitions_offline.when_the_endpoint_restarts_with_a_partitions_step_kept_and_takes_the_partition_offline_as_it_is_claimed` | `Given_an_endpoint_that_takes_ordering_partitions_offline.when_the_endpoint_restarts_with_a_partitions_step_held_and_takes_the_partition_offline_as_it_is_claimed` |
| `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.when_a_steps_tries_fail_and_a_step_of_its_key_and_one_of_another_key_are_sent_after_its_first_try_has_failed` | `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.when_a_steps_handling_attempts_fail_and_a_step_of_its_key_and_one_of_another_key_are_sent_after_its_first_handling_attempt_has_failed` |
| `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.when_a_steps_tries_keep_failing_and_the_endpoint_gives_up_on_it_at_once_and_a_step_of_its_key_is_sent_after_it` | `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.when_a_steps_handling_attempts_keep_failing_and_the_endpoint_gives_up_on_it_at_once_and_a_step_of_its_key_is_sent_after_it` |
| `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.when_a_step_that_gives_up_its_place_and_a_keyed_step_are_sent` | `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.when_a_step_that_is_unordered_and_a_keyed_step_are_sent` |
| `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.IntentionalFailureOfATryException` | `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.IntentionalHandlingAttemptFailureException` |
| `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.IntentionalFailureOfThePartitionerException` | `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.IntentionalPartitionerFailureException` |
| `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.TheOtherEndpoint` | `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.OtherEndpoint` |
| `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.TheEndpoint` | `Given_an_exactly_once_endpoint_that_partitions_its_handling_order_by_key.TestEndpoint` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.when_a_unit_of_work_sends_it_a_step_whose_deferred_handler_gives_up_its_place_and_another_sends_it_a_second_while_the_first_steps_handler_waits_for_another_to_be_handled` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.when_a_unit_of_work_sends_it_a_step_whose_deferred_handler_is_unordered_and_another_sends_it_a_second_while_the_first_steps_handler_waits_for_another_to_be_handled` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.when_a_step_whose_deferred_handler_gives_up_its_place_fails_until_another_is_handled_and_a_second_such_step_is_sent_once_its_first_try_has_failed` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.when_a_step_whose_deferred_handler_is_unordered_fails_until_another_is_handled_and_a_second_such_step_is_sent_once_its_first_handling_attempt_has_failed` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.when_a_step_whose_deferred_handler_keeps_its_place_fails_until_another_is_handled_and_a_step_whose_deferred_handler_gives_it_up_is_sent_once_its_first_try_has_failed` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.when_a_step_whose_deferred_handler_is_ordered_fails_until_another_is_handled_and_a_step_whose_deferred_handler_is_unordered_is_sent_once_its_first_handling_attempt_has_failed` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.when_a_tommand_from_the_other_endpoint_whose_handler_gives_up_its_place_fails_until_another_is_handled_and_a_second_such_tommand_is_sent_once_its_first_try_has_failed` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.when_a_tommand_from_the_other_endpoint_whose_handler_is_unordered_fails_until_another_is_handled_and_a_second_such_tommand_is_sent_once_its_first_handling_attempt_has_failed` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.when_a_tevent_from_the_other_endpoint_whose_handlers_all_give_up_their_place_fails_until_another_is_handled_and_a_second_such_tevent_is_published_once_its_first_try_has_failed` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.when_a_tevent_from_the_other_endpoint_whose_handlers_are_all_unordered_fails_until_another_is_handled_and_a_second_such_tevent_is_published_once_its_first_handling_attempt_has_failed` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.when_a_tevent_from_the_other_endpoint_one_of_whose_handlers_keeps_its_place_fails_for_a_second_and_a_second_such_tevent_is_published_once_its_first_try_has_failed` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.when_a_tevent_from_the_other_endpoint_one_of_whose_handlers_is_ordered_fails_for_a_second_and_a_second_such_tevent_is_published_once_its_first_handling_attempt_has_failed` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.IntentionalFailureOfTheFirstException` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.IntentionalFirstTessageFailureException` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.TheOtherEndpoint` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.OtherEndpoint` |
| `Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order.TheEndpoint` | `Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling.TestEndpoint` |
| `PartitionedHandlingOrderFixture.IntentionalFailureOfATryException` | `PartitionedHandlingOrderFixture.IntentionalHandlingAttemptFailureException` |
| `PartitionedHandlingOrderFixture.TryAgainAfterAMinute` | `PartitionedHandlingOrderFixture.OneMinuteRetryPolicy` |
| `PartitionedHandlingOrderFixture.TheEndpoint` | `PartitionedHandlingOrderFixture.TestEndpoint` |
| `When_an_endpoint_that_partitions_its_handling_order_by_key_stops_with_steps_waiting_and_starts_again.TheEndpoint` | `When_an_endpoint_that_partitions_its_handling_order_by_key_stops_with_steps_waiting_and_starts_again.TestEndpoint` |
| `TessageBus.Given_an_exactly_once_endpoint_whose_handlers_give_up_their_place_in_the_handling_order` | `TessageBus.Given_an_exactly_once_endpoint_whose_handlers_choose_unordered_handling` |

### Concurrency and transactions

| Before | After |
|---|---|
| `Given_an_exactly_once_endpoint_declaring_a_handler_with_a_transaction_timeout_it_cannot_have.TheEndpoint` | `Given_an_exactly_once_endpoint_declaring_a_handler_with_a_transaction_timeout_it_cannot_have.TestEndpoint` |
| `Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout.TheOtherEndpoint` | `Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout.OtherEndpoint` |
| `Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout.TheEndpoint` | `Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout.TestEndpoint` |
| `Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own.TheOtherEndpoint` | `Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_dedicated_threads.OtherEndpoint` |
| `Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own.TheEndpoint` | `Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_dedicated_threads.TestEndpoint` |
| `Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once.when_20_steps_fail_until_another_step_is_handled_and_that_step_is_sent_once_each_of_them_waits_to_be_tried_again` | `Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once.when_20_steps_fail_until_another_step_is_handled_and_that_step_is_sent_once_each_of_them_waits_to_be_retried` |
| `Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once.when_40_steps_each_fail_3_tries_and_wait_a_second_for_a_fourth_which_takes_300_milliseconds` | `Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once.when_40_steps_each_fail_3_handling_attempts_and_wait_a_second_for_a_fourth_which_takes_300_milliseconds` |
| `Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once.IntentionalFailureOfATryException` | `Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once.IntentionalHandlingAttemptFailureException` |
| `Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once.TheEndpoint` | `Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once.TestEndpoint` |
| `TessageBus.Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_threads_of_their_own` | `TessageBus.Given_an_exactly_once_endpoint_whose_handlers_complete_their_tasks_on_dedicated_threads` |
| `TessageBus.Given_an_exactly_once_endpoint_whose_inbox_runs_20_tries_at_once` | `TessageBus.Given_an_exactly_once_endpoint_whose_inbox_runs_20_handling_attempts_at_once` |

### Publication, cancellation and synchronous sends

| Before | After |
|---|---|
| `Given_an_exactly_once_endpoint_declaring_a_tommand_handler_both_deferred_and_not.TheEndpoint` | `Given_an_exactly_once_endpoint_declaring_a_tommand_handler_both_deferred_and_not.TestEndpoint` |
| `Given_an_exactly_once_endpoint_whose_handlers_wait_for_their_token_to_be_cancelled.TheEndpoint` | `Given_an_exactly_once_endpoint_whose_handlers_wait_for_their_token_to_be_cancelled.TestEndpoint` |
| `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.when_the_first_try_of_a_steps_handling_fails` | `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.when_the_first_handling_attempt_for_a_step_fails` |
| `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.StepTry` | `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.StepHandlingAttempt` |
| `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.UnitOfWorkRolledBackOnPurposeException` | `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.IntentionalUnitOfWorkRollbackException` |
| `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.TheOtherEndpoint` | `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.OtherEndpoint` |
| `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.TheEndpoint` | `Given_an_exactly_once_endpoint_with_a_deferred_tommand_handler.TestEndpoint` |
| `When_an_endpoint_schedules_a_tevent.RollBackTheScheduleException` | `When_an_endpoint_schedules_a_tevent.ScheduleRollbackException` |
| `When_an_endpoint_schedules_a_tevent.SubscriberWithoutTheSubscription` | `When_an_endpoint_schedules_a_tevent.UnsubscribedEndpoint` |

### Specification tessages

| Before | After |
|---|---|
| `TessageBus.TeventWhoseSetterFails` | `TessageBus.TeventWithFailingSetter` |
| `TessageBus.TommandWhoseHandlerWaitsForItsCancellation` | `TessageBus.CancellationWaitingTommand` |
| `TessageBus.TeventWhoseHandlerWaitsForItsCancellation` | `TessageBus.CancellationWaitingTevent` |
| `TessageBus.TommandNoEndpointHandles` | `TessageBus.UnhandledTommand` |
| `TessageBus.TommandHandledInline` | `TessageBus.InlineTommand` |
| `TessageBus.StepGivingUpItsPlace` | `TessageBus.UnorderedStep` |
| `TessageBus.StepKeepingItsPlace` | `TessageBus.OrderedStep` |
| `TessageBus.TommandGivingUpItsPlace` | `TessageBus.UnorderedTommand` |
| `TessageBus.TeventWhoseHandlersAllGiveUpTheirPlace` | `TessageBus.UnorderedTevent` |
| `TessageBus.TeventOneOfWhoseHandlersKeepsItsPlace` | `TessageBus.TeventWithOrderedHandler` |
| `TessageBus.StepWithATransactionTimeoutOfASecond` | `TessageBus.OneSecondTransactionTimeoutStep` |
| `TessageBus.TommandWithATransactionTimeoutOfASecond` | `TessageBus.OneSecondTransactionTimeoutTommand` |
| `TessageBus.TeventWhoseHandlersAllHaveATransactionTimeoutOfASecond` | `TessageBus.OneSecondTransactionTimeoutTevent` |
| `TessageBus.TeventOneOfWhoseHandlersHasATransactionTimeoutOfASecond` | `TessageBus.TeventWithOneSecondTimeoutHandler` |
| `TessageBus.StepWhoseHandlerCompletesOnAThreadOfItsOwn` | `TessageBus.DedicatedThreadCompletionStep` |
| `TessageBus.TeventWhoseFirstHandlerCompletesOnAThreadOfItsOwn` | `TessageBus.DedicatedThreadFirstHandlerCompletionTevent` |
| `IHandlingOrderTevent.WhoseHandlersAllGiveUpTheirPlace` | `IHandlingOrderTevent.Unordered` |
| `IHandlingOrderTevent.OneOfWhoseHandlersKeepsItsPlace` | `IHandlingOrderTevent.WithOrderedHandler` |
| `ICancellationTevent.WhoseHandlerWaitsForIt` | `ICancellationTevent.WithCancellationWaitingHandler` |
| `ITransactionTimeoutTevent.WhoseHandlersAllChooseASecond` | `ITransactionTimeoutTevent.WithOneSecondTimeoutForAllHandlers` |
| `ITransactionTimeoutTevent.OneOfWhoseHandlersChoosesASecond` | `ITransactionTimeoutTevent.WithOneSecondTimeoutForOneHandler` |
| `ITaskCompletionTevent.WhoseFirstHandlerCompletesOnAThreadOfItsOwn` | `ITaskCompletionTevent.WithFirstHandlerCompletingOnDedicatedThread` |
