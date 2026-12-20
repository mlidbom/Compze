- **A migration of the domain database's serialized data migrates the document db,** whose SQL layer a migration program's
  container declares, where it was refused before: it is refused when a stored document's type isn't mapped, and it rewrites
  each document, read at the versions the database is at, as the document db writes it now. The document db has no lock of its
  own: the migration of the inboxes and outboxes takes the endpoints' process locks.
