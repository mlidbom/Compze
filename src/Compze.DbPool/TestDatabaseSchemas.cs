namespace Compze.DbPool;

///<summary>Who creates the schemas of the databases a pool reserves for a root container's named domain databases, as registered by<br/>
/// <c>PgSqlTestDatabases</c>, <c>MySqlTestDatabases</c> or <c>MsSqlTestDatabases</c>.</summary>
public enum TestDatabaseSchemas
{
   //review-naming: TestDatabaseSchemas and its values, for schema lending (src/Compze.DbPool/dev_docs/TODO/lending-databases-with-their-schemas.md).

   //wip: The pool sets the schema up in the test's process, as it reserves a database, until the DbPool service lends databases set up
   //   already: schema lending, increment 6.
   ///<summary>The pool sets them up, as it reserves a database, with the tables of every container that uses the database, which each declares<br/>
   /// before the reservation: an endpoint as it is built. An exactly-once endpoint's tables are named by its number in its database, such<br/>
   /// as <c>E1_InboxTessages</c>, rather than by its name, so that the databases of most tests have one schema.</summary>
   ///<remarks>A container that joins a database after it is reserved, such as an endpoint of a host started after another host started<br/>
   /// on the database, throws as it declares tables the database lacks: such a test needs <see cref="CreatedByTheirUsers"/>.</remarks>
   SetUpByThePool,

   ///<summary>The databases' users create them, as in production, and an exactly-once endpoint's tables are named after it. For the<br/>
   /// specifications of what production does.</summary>
   CreatedByTheirUsers
}
