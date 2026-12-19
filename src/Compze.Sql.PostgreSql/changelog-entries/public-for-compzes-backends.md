- What Compze's SQL backends use is public, for implementing storage for Compze components: the connection pools and their
  connections, the command helpers, the schema contributions, the database process locks and their registrations. It moved out
  of the `_internal` namespaces, into `Connections`, `Commands`, `Schema`, `ProcessLocks`, `TestPools` and `Wiring`. The
  package grants its internals to no Compze backend any more.
