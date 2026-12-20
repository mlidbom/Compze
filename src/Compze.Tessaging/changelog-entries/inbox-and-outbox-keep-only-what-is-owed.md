- **An exactly-once endpoint's inbox and outbox no longer grow with what it has handled and delivered.** The inbox deletes a
  handled tessage's row in the unit of work that handles it, where it kept it, marked succeeded, before. The outbox deletes,
  in passes a second apart, what a receiver has received, keeping of each receiver the one received tessage that the next
  tessage's declared predecessor may be, and writes no rows for a tevent no peer subscribes to. Tessages marked failed and
  stranded tessages stay, as before. Measured with commits that wait for the disk, delivery is as fast as before or faster on
  PostgreSQL and SQL Server, and on MySQL but for two of seven scenarios, which measured up to a fifth slower.
  A database that endpoints used before keeps two kinds of rows they wrote, which nothing reads. With the endpoint stopped,
  delete them, `«Name»` being its tables' prefix, its name: `DELETE FROM «Name»_InboxTessages WHERE Status = 1`, and
  `DELETE FROM «Name»_OutboxTessages WHERE TessageId NOT IN (SELECT TessageId FROM «Name»_OutboxTessageDispatching)`. The
  received rows of the outbox's dispatching table go by themselves, a few hundred with each batch a receiver acknowledges.
