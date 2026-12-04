# Specifications of production's schema creation

In production, a domain database's schema is created by the code that uses it: at an endpoint's start, or a container's
first use of the database, its SQL layers' schema creation runs, each layer contributing its tables, under a lock in the
database. An exactly-once endpoint's own tables are named after it. These specifications pin what that must do:

- **Several endpoints creating their schemas in one database at once:**
  `Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once`.
- **An endpoint's start running the schema creation again over its tables and the rows in them:**
  `Given_two_exactly_once_endpoints_restarted_on_their_domain_databases`.
- **The longest endpoint names, in the names of the endpoints' tables and indexes:**
  `Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap`.

Others elsewhere create schemas as production does too:

- `The_schema_creation_of_an_empty_domain_database` and `The_memory_image_state_store_kept_in_tables.on_an_empty_domain_database`,
  a database's first use while every thread-pool thread is held, in `WithEveryThreadPoolThreadHeld`, where their policy keeps them.
- `Given_two_exactly_once_endpoints_joined_to_one_domain_database`, whose endpoints join a database from hosts started at
  different times.

wip: [lending databases with their schemas](../../../src/Compze.DbPool/dev_docs/TODO/lending-databases-with-their-schemas.md)
is to set every other specification's schema up in the DbPool, with Tessaging's tables numbered instead of named after
their endpoints. These specifications will then opt out of both: they reserve their databases without a schema, and keep
the endpoints' names.
