using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MySql._private;

partial class MySqlMemoryImageStateStoreSqlLayer
{
   internal static readonly string SchemaCreationSql =
      $"""

       CREATE TABLE IF NOT EXISTS {Schema.TaggregateTable}
       (
           {Schema.Id}        CHAR(36)     NOT NULL,
           {Schema.ClassName} VARCHAR({Schema.ClassNameLength}) NOT NULL,
           {Schema.Snapshot}  LONGTEXT     NOT NULL,

           PRIMARY KEY ({Schema.Id})
       )
       ENGINE = InnoDB
       DEFAULT CHARACTER SET = utf8mb4;

       CREATE TABLE IF NOT EXISTS {Schema.Ownership} (Slot INT PRIMARY KEY CHECK (Slot = 1), {Schema.Generation} BIGINT NOT NULL) ENGINE = InnoDB;

       CREATE PROCEDURE IF NOT EXISTS AdmitMemoryImageWrite(IN expectedGeneration BIGINT)
       SQL SECURITY INVOKER
       BEGIN
          IF NOT EXISTS (SELECT 1 FROM {Schema.Ownership} WHERE Slot = 1 AND {Schema.Generation} = expectedGeneration FOR SHARE) THEN
             SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = '{Schema.OwnershipLost}';
          END IF;
       END;

       """;
}
