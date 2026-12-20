- **A migration of the domain database's serialized data migrates the tevent store,** whose SQL layer a migration program's
  container declares, where it was refused before: it is refused when the type of a tevent the store reads isn't mapped, and it
  rewrites each such tevent, read at the versions the database is at, as the store writes it now. A tevent that a persisted
  tevent migration replaced or removed, which no read of the store returns, stays at the versions it was stored at, so that an
  application need not map the types it deleted after persisting its tevent migrations. The store has no lock of its own: the
  migration of the inboxes and outboxes takes the endpoints' process locks.
- **Depends on Compze.Teventive.TeventStore,** for its serializer.
