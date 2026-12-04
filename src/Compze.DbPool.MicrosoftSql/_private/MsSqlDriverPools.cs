using Compze.Sql.MicrosoftSql._internal;

namespace Compze.DbPool.MicrosoftSql._private;

///<summary>This process's pools of connections to a SQL Server database: SqlClient's, including pools Compze registered for operations<br/>
/// that commit on their own.</summary>
static class MsSqlDriverPools
{
   ///<summary>Closes the idle connections of every pool for <paramref name="connectionString"/>, as a pool does with each database it returns.</summary>
   internal static void Clear(string connectionString) => IMsSqlConnectionPool.CreateInstance(connectionString).ClearPools();
}
