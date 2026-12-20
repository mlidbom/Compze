# Specifications of production's schema creation

In production, a domain database's schema is created by the code that uses it: at an endpoint's start, or a container's
first use of the database, its SQL layers' schema creation runs, each layer contributing its tables, under a lock in the
database. An exactly-once endpoint's own tables are named after it. The specifications cover three cases.

- **Several endpoints creating their schemas in one database at once:**
  `ProductionSchemaCreation.Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once`.
- **An endpoint's start running the schema creation again over its tables and the rows in them:**
  `ProductionSchemaCreation.Given_two_exactly_once_endpoints_restarted_on_their_domain_databases`.
- **The longest endpoint names, in the names of the endpoints' tables and indexes:**
  `ProductionSchemaCreation.Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap`.

Others elsewhere create schemas as production does too:

- `WithEveryThreadPoolThreadHeld.The_schema_creation_of_an_empty_domain_database` and `The_memory_image_state_store_stored_in_tables.on_an_empty_domain_database`,
  which first use the database while every thread-pool thread is held. `CodePolicies.EveryThreadPoolThreadHeldNamespacePolicy` checks their namespace.
- `Tessaging.Given_two_exactly_once_endpoints_joined_to_one_domain_database`, whose endpoints join a database from hosts started at
  different times.

Every other specification's pool sets its databases' schemas up as it reserves them, and numbers Tessaging's tables, such
as `E1_InboxTessages`, instead of naming them after their endpoints.
These register their pools with `TestDatabaseSchemas.CreatedByTheirUsers`, which leaves the schemas to the databases' users
and preserves the spelling of each endpoint's tables. A specification of production's schema creation that doesn't would pass while specifying
nothing of it.
