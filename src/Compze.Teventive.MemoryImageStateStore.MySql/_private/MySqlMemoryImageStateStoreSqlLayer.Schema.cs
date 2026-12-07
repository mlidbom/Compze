using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MySql._private;

partial class MySqlMemoryImageStateStoreSqlLayer
{
   ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which MySQL<br/>
   /// computes as it writes the row.</summary>
   const string SnapshotHashColumn = $"{Schema.SnapshotHash} BINARY(32) GENERATED ALWAYS AS (UNHEX(SHA2({Schema.Snapshot}, 256))) STORED";

   ///<summary>Whether the taggregate table has the hash's column: one an earlier version created hasn't.</summary>
   const string TheSnapshotHashColumnExists =
      $"SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{Schema.TaggregateTable}' AND COLUMN_NAME = '{Schema.SnapshotHash}'";

   ///<summary>Adds the hash's column to a table an earlier version created, and MySQL computes it for every row the table holds.</summary>
   const string AddTheSnapshotHashColumn = $"ALTER TABLE {Schema.TaggregateTable} ADD COLUMN {SnapshotHashColumn}";

   internal static readonly string SchemaCreationSql =
      $"""

       CREATE TABLE IF NOT EXISTS {Schema.TaggregateTable}
       (
           {Schema.Id}        CHAR(36)     NOT NULL,
           {Schema.ClassName} VARCHAR({Schema.ClassNameLength}) NOT NULL,
           {Schema.Snapshot}  LONGTEXT     NOT NULL,
           {SnapshotHashColumn},

           PRIMARY KEY ({Schema.Id})
       )
       ENGINE = InnoDB
       DEFAULT CHARACTER SET = utf8mb4;

       CREATE TABLE IF NOT EXISTS {Schema.Ownership} (Slot INT PRIMARY KEY CHECK (Slot = 1), {Schema.Generation} BIGINT NOT NULL) ENGINE = InnoDB;

       """;
}
