# Specifications of production's schema creation

In production, a domain database's schema is created by the code that uses it: at an endpoint's start, or a container's
first use of the database, its SQL layers' schema creation runs, each layer contributing its tables, under a lock in the
database. An exactly-once endpoint's own tables are named after it. The specifications cover four cases.

- **Several endpoints creating their schemas in one database at once:**
  `ProductionSchemaCreation.Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once`.
- **An endpoint's start running the schema creation again over its tables and the rows in them:**
  `ProductionSchemaCreation.Given_two_exactly_once_endpoints_restarted_on_their_domain_databases`.
- **An endpoint's start adding the tables that an earlier version of Compze didn't create, beside its other tables and the rows in them:**
  `ProductionSchemaCreation.Given_an_exactly_once_endpoint_restarted_on_a_domain_database_with_the_tables_of_0_111_0_alpha`.
- **The longest endpoint names, in the names of the endpoints' tables and indexes:**
  `ProductionSchemaCreation.Given_two_exactly_once_endpoints_whose_names_are_at_the_28_character_cap`.

Another elsewhere creates schemas as production does too:

- `SharedDomainDatabases.Given_two_exactly_once_endpoints_joined_to_one_domain_database`, whose endpoints join a database from hosts started at
  different times.

Every other specification's pool sets its databases' schemas up as it reserves them, and numbers Tessaging's tables, such
as `E1_InboxTessages`, instead of naming them after their endpoints.
These register their pools with `TestDatabaseSchemas.CreatedByUsers`, which leaves the schemas to the databases' users
and preserves the spelling of each endpoint's tables. A specification of production's schema creation that doesn't would pass while specifying
nothing of it.
