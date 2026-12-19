---
name: feedback-compze-begins-the-transactions-it-manages
description: "Nothing in Compze that manages transactions accepts one that code outside it already began (Magnus 2026-12-19): unit-of-work runners and scoped Tessaging refuse an ambient transaction instead of joining it"
metadata:
  type: feedback
---

Nothing in Compze that manages transactions lets code outside it have begun the transaction already. Magnus, 2026-12-19, on
topic 98feb0e20dea4ad98c40d4d1fdff2768: "Yes. Nothing in compze that manages transactions allow some other external code to
have already created one." Earlier the same day, on topic dc9b368af26b48fc8f20e437e96a9d61, he ruled that a unit of work
refuses to start inside an existing transaction.

**Why:** a unit of work keeps its promises only if it owns the commit. When it joined a caller's transaction, the call
returned success while the outer transaction could still roll back, and the work after the commit ran after the unit of
work's scope was gone. That's how a forced shutdown leaked a SQL connection (topic 4313bcff2db24735919a5764af547692).

**How to apply:** a Compze surface that begins, joins or commits a transaction, such as the unit-of-work runners,
`UnitOfWorkResolver.From` for tevent publication, scheduling and tommand sends, or taggregate changes, refuses an ambient
transaction it didn't begin, with a `State` assertion (an `InvalidOperationException`) saying to start outside any
transaction. Never add a path that joins one. Utilities that only wrap `TransactionScope` for any caller, such as
`TransactionScopeBX.Execute`, aren't such surfaces. Implemented by the pow unit-of-work-refuses-an-existing-transaction
(4ce765fa1496a7b0b2fa20dded266035).
