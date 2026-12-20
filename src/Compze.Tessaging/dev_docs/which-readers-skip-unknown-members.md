# Which readers skip unknown members

An older reader can use the part of a result or published tevent it understands.
It cannot safely carry out only part of a request or restore only part of its own state.
The read decides this for the whole value, including nested members.

| Reader | What it reads | Unknown members |
| --- | --- | --- |
| Typermedia client | A tuery or tommand result | Skip |
| Typermedia endpoint | A tuery or tommand | Reject before calling the handler |
| Tessaging subscriber | An exactly-once or best-effort tevent from another endpoint | Skip |
| Tessaging executor | A tommand, including a deferred one sent to itself | Reject |
| Tessaging publisher | Its scheduled publication or the tessages it must deliver again on a completion retry | Reject |
| Tevent store, taggregate snapshot store, DocumentDb | The owner's stored values | Reject |

Compze retains no copy of a skipped member on the object. A type that declares
`[JsonExtensionData]` explicitly takes those values in, as before. `[RemovedMembers]`
still declares what to discard. The type map, required members and the format of known
values still apply. An unknown tevent type still stops the subscriber.

## Exactly once, in order

The outbox binds the body to its receivers and numbers committed rows per pair.
It sends that body again after a crash. A lost acknowledgement or a failure to mark
receipt can repeat delivery to the same inbox. Neither causes a fresh serialization
or a fresh routing decision. Replacing a handler at another endpoint cannot move the
row to that endpoint's independent deduplication history.

The inbox saves the original body and advances the sender's high-water mark in one
transaction. It reads a new tevent for any observers inside that transaction. A read
failure still rolls back the batch. The sender's turn covers registration and queueing,
so a redelivery cannot overtake the original. Only new admissions enter the queues.
After a crash the receiver queues unhandled rows before taking new arrivals.

`TransportTessage.Incoming` knows the kind from the mapped envelope on first receipt,
recovery and administrative retry. Observers and handlers read the same kind of
value, with the same identity checks. Skipping a member changes no inbox row, order,
handling transaction or retry policy. Best-effort delivery uses the same reader
without a durable inbox. A durable tommand's rejection is a handling failure at the
receiver. A typermedia caller receives a rejection in the response to its call.

## The publisher's copy

`ScheduledTeventPublication` is a private tommand in the publisher's inbox. When due,
the publisher reads the tevent inside it and publishes it anew. Skipping there would
erase data from the publication. Likewise `AtLeastOnce.PendingTommandResult` needs every member
when it restores a handler's outputs after rollback. Both use the strict reader.

When a taggregate both stores and publishes a tevent, the tevent store reads its own
history strictly. Only a subscriber reading the published copy skips unknown members.
