using Compze.TypeIdentifiers.Interning.PostgreSql._private;

namespace Compze.TypeIdentifiers.Interning.PostgreSql;

///<summary>The type-id interner's tables in a PostgreSQL database.</summary>
public static class PgSqlTypeIdInternerTables
{
   ///<summary>The statements that create the interner's tables where they don't exist yet: for an application that creates its database's<br/>
   /// tables in one batch before the database's first use. The interner otherwise creates them itself, before it first uses them.</summary>
   public static IReadOnlyList<string> CreationStatements => PgSqlTypeIdInternerPersistence.SchemaCreationStatements;
}
