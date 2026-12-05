using Compze.Sql.PostgreSql._internal;

namespace Compze.DbPool.PostgreSql._private;

///<summary>Sets a database the DbPool service lent up with the schema its pool declared: the tables the containers that use it leave to the<br/>
/// pool, created as their schema managers would have created them at the database's first use.</summary>
static class PgSqlSchemaSetUp
{
   ///<summary>Runs <paramref name="statements"/> in the database at <paramref name="connectionString"/>, as a <see cref="PgSqlSqlLayerSchemaManager"/> runs them.</summary>
   internal static void Run(string connectionString, IReadOnlyList<string> statements) =>
      new PgSqlSqlLayerSchemaManager(IPgSqlConnectionPool.CreateInstance(connectionString), statements).EnsureSchemaInitialized();
}
