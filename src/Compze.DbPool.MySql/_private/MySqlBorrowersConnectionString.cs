using MySqlConnector;

namespace Compze.DbPool.MySql._private;

///<summary>The connection string a process borrows a MySQL database with: the one the DbPool service lent, with MySqlConnector closing a<br/>
/// connection once it has been idle for about 10 seconds, and keeping none open for good. Not by its age, as <c>ConnectionLifeTime</c><br/>
/// would, which closes a connection as it is returned once it is older, however busy.</summary>
///<remarks>A pool returning a database closes none of the process's connections to it, so that its next borrower in the process reuses them:<br/>
/// this pruning alone bounds how many the process keeps. Here, not in the service's strings, so that it holds whatever service lends them.</remarks>
static class MySqlBorrowersConnectionString
{
   internal static string From(string lentConnectionString) =>
      new MySqlConnectionStringBuilder(lentConnectionString) { MinimumPoolSize = 0, ConnectionIdleTimeout = 10, ConnectionLifeTime = 0 }.ConnectionString;
}