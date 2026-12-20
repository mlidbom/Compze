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
