using Compze.TypeIdentifiers.Interning.MicrosoftSql._private;
using Microsoft.Data.SqlClient;

namespace Compze.TypeIdentifiers.Interning.MicrosoftSql;

///<summary>The SQL Server database that the type-id interner keeps its tables in, as the application that hosts the interner gives it:<br/>
/// how the interner opens its connections there.</summary>
///<remarks>The interner takes part in no transaction. It opens each connection with the ambient transaction suppressed, with settings of<br/>
/// its own that give it a driver pool of its own, so that what it interns commits on its own, and it never waits for a connection that a<br/>
/// unit of work holds. So it asks for a new connection each time, never for one the application is using.</remarks>
public interface IMsSqlTypeIdInternerDatabase
{
   //wip: proposed on topic "Type identifiers blocker: how Compze hands the interner its database". Nothing uses it until the
   //   backends move onto their copies of Compze.Sql.

   ///<summary>Opens a new connection to the database, with the settings <paramref name="itsSettings"/> sets on its connection string, such<br/>
   /// as the interner's own application name and pool size. The interner disposes it.</summary>
   SqlConnection OpenConnection(Action<SqlConnectionStringBuilder> itsSettings);

   ///<summary>The database <paramref name="connectionString"/> reaches.</summary>
   static IMsSqlTypeIdInternerDatabase At(string connectionString) => new MsSqlDatabaseAtAConnectionString(connectionString);
}
