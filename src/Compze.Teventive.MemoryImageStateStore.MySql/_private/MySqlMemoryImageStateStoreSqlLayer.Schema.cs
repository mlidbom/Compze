using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MySql._private;

partial class MySqlMemoryImageStateStoreSqlLayer
{
   ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which MySQL<br/>
   /// computes as it writes the row.</summary>
   const string SnapshotHashColumn = $"{Schema.SnapshotHash} BINARY(32) GENERATED ALWAYS AS (UNHEX(SHA2({Schema.Snapshot}, 256))) STORED";

   ///<summary>Adds the hash's column to a table created before it existed, and MySQL computes it for every row the table holds.</summary>
   ///<remarks>Through a procedure, dropped once it has run: MySQL has no <c>ADD COLUMN IF NOT EXISTS</c>, and a prepared statement would need a<br/>
   /// user variable, which a connection string may not allow.</remarks>
   const string AddTheSnapshotHashToATableCreatedBeforeIt =
      $"""
       DROP PROCEDURE IF EXISTS AddTheMemoryImageSnapshotHash;
       CREATE PROCEDURE AddTheMemoryImageSnapshotHash()
       BEGIN
          IF NOT EXISTS(SELECT 1 FROM information_schema.COLUMNS
                        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{Schema.TaggregateTable}' AND COLUMN_NAME = '{Schema.SnapshotHash}') THEN
             ALTER TABLE {Schema.TaggregateTable} ADD COLUMN {SnapshotHashColumn};
          END IF;
       END;
       CALL AddTheMemoryImageSnapshotHash();
       DROP PROCEDURE AddTheMemoryImageSnapshotHash;
       """;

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

       {AddTheSnapshotHashToATableCreatedBeforeIt}

       CREATE TABLE IF NOT EXISTS {Schema.Ownership} (Slot INT PRIMARY KEY CHECK (Slot = 1), {Schema.Generation} BIGINT NOT NULL) ENGINE = InnoDB;

       """;
}
