namespace Compze.DbPool;

///<summary>Who creates the schemas of the databases a pool reserves for a root container's named domain databases, as registered by<br/>
/// <c>PgSqlTestDatabases</c>, <c>MySqlTestDatabases</c> or <c>MsSqlTestDatabases</c>.</summary>
public enum TestDatabaseSchemas
{
   //review-naming: TestDatabaseSchemas and its values, for schema lending (src/Compze.DbPool/dev_docs/TODO/lending-databases-with-their-schemas.md).

   //wip: SetUpByThePool numbers the tables, and the pool sets nothing up yet: schema lending, increments 5 and 6.
   ///<summary>The pool sets them up. An exactly-once endpoint's tables are named by its number in its database, such as <c>E1_InboxTessages</c>,<br/>
   /// rather than by its name, so that the databases of most tests have one schema.</summary>
   SetUpByThePool,

   ///<summary>The databases' users create them, as in production, and an exactly-once endpoint's tables are named after it. For the<br/>
   /// specifications of what production does.</summary>
   CreatedByTheirUsers
}
