using Compze.Sql.MySql._internal;

namespace Compze.DbPool.MySql._private;

///<summary>Sets a database the DbPool service lent up with the schema its pool declared: the tables the containers that use it leave to the<br/>
/// pool, created as their schema managers would have created them at the database's first use.</summary>
static class MySqlSchemaSetUp
{
   ///<summary>Runs <paramref name="statements"/> in the database at <paramref name="connectionString"/>, as a <see cref="MySqlSqlLayerSchemaManager"/> runs them.</summary>
   internal static void Run(string connectionString, IReadOnlyList<string> statements) =>
      new MySqlSqlLayerSchemaManager(IMySqlConnectionPool.CreateInstance(connectionString), statements).EnsureSchemaInitialized();
}
