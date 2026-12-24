- **Two new tables for each exactly-once endpoint,** `«Name»_OutboxHeldTevents` and `«Name»_OutboxHeldTeventTypeClosures`, created as the
  endpoint starts, also in an existing database. The outbox stores in them which exactly-once tevents it holds for endpoints that
  are required and not discovered yet. Compze.Tessaging's changelog says more.
