---
name: project_inbox_outbox_delete_at_once
description: "Since Compze 0.83.0-alpha (2026-12-20) the inbox deletes handled rows and the outbox forgets received ones in passes a second apart; Magnus chose this over a retention window and a cleanup job \"for now\", and values the history for investigating problems; the MySQL cost waits."
metadata:
  node_type: memory
  type: project
  originSessionId: 6010719f-bd35-4065-abf6-0de33deca1b6
  modified: 2026-12-20T11:27:59.858Z
---

Since Compze 0.83.0-alpha (2026-12-20), an exactly-once endpoint stores only what it still owes: the inbox deletes a
handled tessage's row in the unit of work that handles it; the outbox's forgetting (`Outbox.Forgetting`) deletes received
rows in passes a second apart, storing of each receiver the last received row below its first unreceived one, which the
next declared predecessor may be; a tevent nobody subscribes to stores no rows. The measurements of both models are in
`dev_docs/measurements/deleting-handled-tessages-at-once-or-keeping-them.md`.

**Why:** Cloyt's domain database had 92,000 handled tessages that nothing read. Magnus's gut was a careful cleanup job at
low load; the numbers showed the inbox's delete costs nothing at peak, while a job under load cut throughput 3–40% and left
SQL Server's tessage-id index 1% full. He chose deleting at once "for now", and said the history for investigating
problems "is not to be sneezed at".

**How to apply:**
- If keeping a history comes back, start from that document: retention needs its own index for the job's order, and
  must not run under load.
- Forgetting in the acknowledgement's transaction, or once per acknowledgement, cost MySQL and SQL Server up to a third:
  keep the forgetting off the delivery stream's path, and coalesced.
- Two MySQL scenarios still measure up to a fifth slower (a `performance:` comment at `Outbox.Forgetting`). Magnus,
  2026-12-20: "Fine tuning performance on MySql can wait."
- Any change to what the outbox deletes goes through the declared-predecessor argument at
  `ITessagingSqlLayer.IOutboxSqlLayer.GetTheReceivedTessagesNoPredecessorNeedsAsync`: [[feedback_exactly_once_in_order_is_a_cornerstone]].
