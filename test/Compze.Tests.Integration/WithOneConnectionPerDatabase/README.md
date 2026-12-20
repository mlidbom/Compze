# Specifications on a pool of one connection

Each specification here runs Compze's own database operations on a test database pool that gives each database one
pooled connection, `Max Pool Size` 1 (`MatrixDbPoolRegistrations.RegisterSingleConnectionMatrixDbPool`, in Compze.Tests.Infrastructure),
and requires that they complete. A transaction holds its connection until it completes. An operation that needed a second
connection from the same pool meanwhile waits for it until the driver's connection timeout, and fails here at once. Under
load it deadlocks at any pool size: it waits for a connection that others hold while they wait the same way.

Topic `3db0645793aa402fa98d75c7ed524096`, "Specify that Compze never holds one connection while waiting for another".

- **One class per operation, run on every persistence layer with `[PCT]`.** A gap is a database operation of Compze's
  without a class here or elsewhere below.
- **Run them** with `C-Test -Filter "FullyQualifiedName~.WithOneConnectionPerDatabase."`.
- **Not covered, by design:** a consumer's handler that waits, while it runs, for other work that needs a connection to
  the same database. That is the consumer's design: the published delivery guarantees say why it deadlocks.

## The operations

| Operation | Specification |
|---|---|
| A unit of work over the tevent store, the document db and the memory image state store kept in the database's tables, synchronous and asynchronous: their first use, creating their tables, the memory image's first load inside the unit of work, and its refusal of the tables while another start holds them, getting each for update, deleting each | `A_unit_of_work_over_the_tevent_store_the_document_db_and_the_memory_image` |
| An exactly-once handler holding its claim, with the endpoint that sent its tommand on the same database: the claim, the handler's work in all three stores, its exactly-once tevent's outbox and the subscriber's own claim, and a failed try recorded and tried again | `An_exactly_once_handler_holding_its_claim` |
| The type-id interner, which reads and writes through a pool of its own: interning inside a unit of work holding the only connection, while another holds it, and committing whatever the unit of work does | `The_interner` |
| More units of work at once than the pool has connections, getting one user for update | `CQRS.TeventStore.Given_a_tevent_store_holding_a_user` |
| A nontransactional at-least-once tommand handler, its tries and their records | `Compze.Tessaging.Specifications`: `AtLeastOnce.When_a_tommand_has_a_nontransactional_handler`, `AtLeastOnce.When_running_a_bound_tommand_method`, `AtLeastOnce.When_an_endpoint_whose_container_registers_a_FakeTimeProvider_gives_up_on_a_tommand` |
| A scheduled tevent, from its scheduling to its publication | `Compze.Tessaging.Specifications`: `TessageBus.When_an_endpoint_schedules_a_tevent`; here: `Clock.Given_an_exactly_once_endpoint_whose_container_registers_the_consumers_FakeTimeProvider` |
| A long operation's steps, in and outside the inbox's transaction | `Tessaging.LongOperations.When_a_reload_cannot_confirm_its_external_start` |

## What the pool of one found

- **The memory image's first load,** 2026-12-10: it read in a transaction of its own on the domain database's pool, so a
  first load inside a unit of work waited for a second connection. Loads now read on a pool of their own, "Compze memory
  image loads".
- **A refused take of a database process lock,** 2026-12-10: the process locks read the holder for the refusal on the
  database's pool, so a memory image refused its tables inside a unit of work failed with the driver's pool timeout, not the
  refusal naming the holder. They read it on a session of their own pool, "Compze process locks", now.
