namespace Compze.Sql.Common._internal;

///<summary>Where a server database a container uses comes from, which decides whether disposing the container closes this process's<br/>
/// idle connections to it.</summary>
enum ServerDatabaseOrigin
{
   ///<summary>The application's own database, named in its configuration: disposing the container closes this process's idle<br/>
   /// connections to it, so that the application can drop the database once it has disposed what used it.</summary>
   ApplicationConfiguration,

   ///<summary>A database the root's test database pool lends, such as a DbPool's: the pool decides when the process lets go of its idle<br/>
   /// connections to it. A DbPool keeps those to the SQL Server databases its process returned last, for its next borrower of one to reuse.</summary>
   TestDatabasePool
}
