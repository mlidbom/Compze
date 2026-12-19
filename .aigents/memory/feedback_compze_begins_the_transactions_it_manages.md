---
name: feedback-compze-begins-the-transactions-it-manages
description: "What in Compze manages a transaction, beginning and committing it as the unit-of-work runners do, refuses one that outside code already began (Magnus 2026-12-19); what only takes part, such as scoped Tessaging, DocumentDb and the SQL pools, joins the ambient transaction as before"
metadata:
  type: feedback
---

Nothing in Compze that manages transactions lets code outside it have begun the transaction already. Magnus, 2026-12-19, on
topic 98feb0e20dea4ad98c40d4d1fdff2768: "Yes. Nothing in compze that manages transactions allow some other external code to
have already created one." Earlier the same day, on topic dc9b368af26b48fc8f20e437e96a9d61, he ruled that a unit of work
refuses to start inside an existing transaction.

**The line is managing versus taking part.** Managing means beginning the transaction and deciding its commit, as the
unit-of-work runners (`IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork` and its forms) do. What only takes part in the
ambient transaction doesn't refuse one: scoped Tessaging (`UnitOfWorkResolver.From` for tevent publication, scheduling and
tommand sends, which hooks its work onto the transaction's completion), the DocumentDb session, the SQL connection pools
and `TransactionScopeBX`. Magnus, 2026-12-19, on topic c8b2ba0f38494ae888bb2c6a6cb6591d: "the DocumentDb session is not
responsible for managing transactions. It just takes part." And on 98feb0e2, stopping a refusal in scoped Tessaging: "This
does NOT manage a transaction?"

**Why:** a unit of work keeps its promises only if it owns the commit. When it joined a caller's transaction, the call
returned success while the outer transaction could still roll back, and the work after the commit ran after the unit of
work's scope was gone. That's how a forced shutdown leaked a SQL connection (topic 4313bcff2db24735919a5764af547692).

**How to apply:** a Compze surface that begins and commits a transaction refuses an ambient transaction it didn't begin,
with a `State` assertion (an `InvalidOperationException`) saying to start outside any transaction. A participant keeps
joining whatever transaction is ambient. Before calling something a transaction manager, check that it begins or commits
one: I first wrote this memory with scoped Tessaging among the managers, and Magnus stopped the haigent building it.
Implemented by the pow unit-of-work-refuses-an-existing-transaction (4ce765fa1496a7b0b2fa20dded266035).
