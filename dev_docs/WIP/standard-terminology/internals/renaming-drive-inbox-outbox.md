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
