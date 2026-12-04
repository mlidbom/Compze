using Npgsql;

namespace Compze.DbPool.PostgreSql._private;

///<summary>The connection string a process borrows a PostgreSQL database with: the one the DbPool service lent, with Npgsql closing a<br/>
/// connection once it has been idle for 10 seconds, and keeping none open for good.</summary>
///<remarks>A pool returning a database closes none of the process's connections to it, so that its next borrower in the process reuses them:<br/>
/// this pruning alone bounds how many the process keeps. Here, not in the service's strings, so that it holds whatever service lends them.</remarks>
static class PgSqlBorrowersConnectionString
{
   internal static string From(string lentConnectionString) =>
      new NpgsqlConnectionStringBuilder(lentConnectionString) { MinPoolSize = 0, ConnectionIdleLifetime = 10 }.ConnectionString;
}