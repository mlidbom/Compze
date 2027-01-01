using System.Globalization;
using Compze.Internals.Sql.MySql.Connections;
using Compze.Internals.TransactionsBX;
using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MySql._private;

partial class MySqlMemoryImageStateStoreSqlLayer
{
   ///<summary>Adds the version's column to a taggregate table created before rows held the version.</summary>
   ///<remarks>The column is checked for here, rather than in the schema's SQL: MySQL has no <c>ADD COLUMN IF NOT EXISTS</c>, and a conditional<br/>
   /// in SQL would need a procedure, which each consumer's database user would need privileges to create, or a user variable, which a<br/>
   /// connection string may not allow. Outside any transaction, since MySQL commits the transaction an <c>ALTER TABLE</c> runs in. Only one<br/>
   /// memory image at a time uses the tables, holding their lock as it loads, so no other adds the column meanwhile.</remarks>
   sealed class VersionColumnCreation
   {
      //todo: Remove this class, and MySqlMemoryImageStateStoreSqlLayer.EnsureSchemaInitialized, which runs it, once Cloyt's databases have the
      //   column: see the todo in MsSqlMemoryImageStateStoreSqlLayer.Schema.cs. The loads then call
      //   MySqlSqlLayerSchemaManager.EnsureSchemaInitialized, as the other layers' do.

      ///<summary>How many version columns the taggregate table has: none, if it was created before rows held the version.</summary>
      const string CountVersionColumnsSql =
         $"SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{Schema.TaggregateTable}' AND COLUMN_NAME = '{Schema.Version}'";

      const string AddVersionColumnSql = $"ALTER TABLE {Schema.TaggregateTable} ADD COLUMN {VersionColumn}";

      readonly IMySqlConnectionPool _connectionPool;
      bool _columnExists;

      internal VersionColumnCreation(IMySqlConnectionPool connectionPool) => _connectionPool = connectionPool;

      ///<summary>Adds the column if the table lacks it, unless an earlier call has found or added it: a call that fails leaves it to the next.<br/>
      /// Called once the table exists, as the store loads, so by one thread at a time.</summary>
      internal void EnsureColumnExists()
      {
         if(_columnExists) return;
         TransactionScopeBX.SuppressAmbient(() =>
         {
            if(!HasColumn()) _connectionPool.ExecuteNonQuery(AddVersionColumnSql);
         });
         _columnExists = true;
      }

      bool HasColumn() => Convert.ToInt64(_connectionPool.ExecuteScalar(CountVersionColumnsSql), CultureInfo.InvariantCulture) > 0;
   }
}
