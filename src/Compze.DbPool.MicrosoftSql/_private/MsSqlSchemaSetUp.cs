using Compze.Sql.MicrosoftSql._internal;

namespace Compze.DbPool.MicrosoftSql._private;

///<summary>Sets a database the DbPool service lent up with the schema its pool declared: the tables the containers that use it leave to the<br/>
/// pool, created as their schema managers would have created them at the database's first use.</summary>
static class MsSqlSchemaSetUp
{
   ///<summary>Runs <paramref name="statements"/> in the database at <paramref name="connectionString"/>, as a <see cref="MsSqlSqlLayerSchemaManager"/> runs them.</summary>
   internal static void Run(string connectionString, IReadOnlyList<string> statements) =>
      new MsSqlSqlLayerSchemaManager(IMsSqlConnectionPool.CreateInstance(connectionString), statements).EnsureSchemaInitialized();
}
