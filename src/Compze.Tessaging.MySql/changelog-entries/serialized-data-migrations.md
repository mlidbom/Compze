- **A migration of the domain database's serialized data migrates the inboxes and outboxes** of every endpoint in the
  database's catalog, whose SQL layer a migration program's container declares: it takes each endpoint's process lock, and is
  refused while an endpoint runs; it is refused when a stored tessage's type isn't mapped, saying of a type whose tessages are
  all delivered that they may be deleted instead; and it rewrites each stored tessage, read at the versions the database is
  at as the endpoint reads it, as the endpoint writes it now. A tevent the endpoint scheduled to publish is rewritten too.
- **A container that declares the Tessaging SQL layer checks the database's serialized data versions** as it first uses the
  database, and refuses a database that isn't at its build's versions, with a message that says what to do.
- **The Tessaging SQL layer works in a container that hosts no endpoint,** such as a migration program's: such a container
  creates no endpoint tables, and uses those the endpoints created.
- **Requires Compze.Internals.Sql 0.78.0-alpha (was 0.77.0-alpha), and Compze.Internals.Sql.SerializedData 0.78.0-alpha, a new dependency:** what a store's migrator implements.
