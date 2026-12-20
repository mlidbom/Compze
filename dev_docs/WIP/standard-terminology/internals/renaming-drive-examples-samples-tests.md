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
