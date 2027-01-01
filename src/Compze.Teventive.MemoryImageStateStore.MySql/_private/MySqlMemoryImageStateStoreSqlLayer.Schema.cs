using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MySql._private;

partial class MySqlMemoryImageStateStoreSqlLayer
{
   ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which MySQL<br/>
   /// computes as it writes the row.</summary>
   const string SnapshotHashColumn = $"{Schema.SnapshotHash} BINARY(32) GENERATED ALWAYS AS (UNHEX(SHA2({Schema.Snapshot}, 256))) STORED";

   const string VersionColumn = $"{Schema.Version} INT NOT NULL DEFAULT {Schema.InitialVersion}";

   ///<summary>How many version columns the taggregate table has: none, if it was created before rows held the version.</summary>
   const string CountVersionColumnsSql =
      $"SELECT COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{Schema.TaggregateTable}' AND COLUMN_NAME = '{Schema.Version}'";

   const string AddVersionColumnSql = $"ALTER TABLE {Schema.TaggregateTable} ADD COLUMN {VersionColumn}";

   internal static readonly string SchemaCreationSql =
      $"""

       CREATE TABLE IF NOT EXISTS {Schema.TaggregateTable}
       (
           {Schema.Id}        CHAR(36)     NOT NULL,
           {Schema.TypeId} VARCHAR({Schema.TypeIdLength}) NOT NULL,
           {VersionColumn},
           {Schema.Snapshot}  LONGTEXT     NOT NULL,
           {SnapshotHashColumn},

           PRIMARY KEY ({Schema.Id})
       )
       ENGINE = InnoDB
       DEFAULT CHARACTER SET = utf8mb4;

       CREATE TABLE IF NOT EXISTS {Schema.Ownership} (Slot INT PRIMARY KEY CHECK (Slot = 1), {Schema.Generation} BIGINT NOT NULL) ENGINE = InnoDB;

       """;
}
