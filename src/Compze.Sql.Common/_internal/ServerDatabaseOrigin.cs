namespace Compze.Sql.Common._internal;

///<summary>Where a server database a container uses comes from, which decides whether disposing the container closes this process's<br/>
/// idle connections to it.</summary>
enum ServerDatabaseOrigin
{
   ///<summary>The application's own database, named in its configuration: disposing the container closes this process's idle<br/>
   /// connections to it, so that the application can drop the database once it has disposed what used it.</summary>
   ApplicationConfiguration,

   ///<summary>A database the root's test database pool lends, such as the DbPool's: the pool decides what becomes of it, and<br/>
   /// disposing the container leaves this process's idle connections to it for the pool's next borrower in the process, until the<br/>
   /// driver closes them for being idle.</summary>
   TestDatabasePool
}
