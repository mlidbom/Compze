using Compze.TypeIdentifiers.Interning.MicrosoftSql._private;

namespace Compze.TypeIdentifiers.Interning.MicrosoftSql;

///<summary>The type-id interner's tables in a SQL Server database.</summary>
public static class MsSqlTypeIdInternerTables
{
   //wip: proposed on topic "Type identifiers blocker: how Compze hands the interner its database". Nothing uses it until the
   //   backends move onto their copies of Compze.Sql.

   ///<summary>The SQL that creates the interner's tables where they don't exist yet: for an application that creates its database's tables<br/>
   /// in one batch before the database's first use. The interner otherwise creates them itself, before it first uses them.</summary>
   public static string CreationSql => MsSqlTypeIdInternerPersistence.SchemaCreationSql;
}
