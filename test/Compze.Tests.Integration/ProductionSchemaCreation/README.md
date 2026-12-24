# Specifications of production's schema creation

In production, a domain database's schema is created by the code that uses it: at an endpoint's start, or a container's
first use of the database, its SQL layers' schema creation runs, each layer contributing its tables, under a lock in the
database. These specifications are of endpoints with stores, whose layers create their
tables beside the endpoint's. Those of the endpoint's own tables are in Compze.Tessaging.IntegrationSpecifications.

- **Several endpoints creating their schemas in one database at once:**
  `ProductionSchemaCreation.Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once`.
- **An endpoint's start running the schema creation again over its tables and the rows in them:**
  `ProductionSchemaCreation.Given_an_exactly_once_endpoint_with_stores_restarted_on_its_domain_database`.

Others elsewhere create schemas as production does too:

- `WithEveryThreadPoolThreadHeld.The_schema_creation_of_an_empty_domain_database` and `The_memory_image_state_store_stored_in_tables.on_an_empty_domain_database`,
  which first use the database while every thread-pool thread is held. `CodePolicies.EveryThreadPoolThreadHeldNamespacePolicy` checks their namespace.

Every other specification's pool sets its databases' schemas up as it reserves them, and numbers Tessaging's tables, such
as `E1_InboxTessages`, instead of naming them after their endpoints.
These register their pools with `TestDatabaseSchemas.CreatedByUsers`, which leaves the schemas to the databases' users
and preserves the spelling of each endpoint's tables. A specification of production's schema creation that doesn't would pass while specifying
nothing of it.
