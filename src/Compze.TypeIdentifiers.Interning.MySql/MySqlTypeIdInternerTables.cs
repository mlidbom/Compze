using Compze.TypeIdentifiers.Interning.MySql._private;

namespace Compze.TypeIdentifiers.Interning.MySql;

///<summary>The type-id interner's tables in a MySQL database.</summary>
public static class MySqlTypeIdInternerTables
{
   ///<summary>The SQL that creates the interner's tables where they don't exist yet: for an application that creates its database's tables<br/>
   /// in one batch before the database's first use. The interner otherwise creates them itself, before it first uses them.</summary>
   public static string CreationSql => MySqlTypeIdInternerPersistence.SchemaCreationSql;
}
