using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.PostgreSql._private;

partial class PgSqlMemoryImageStateStoreSqlLayer
{
   ///<summary>The statements that create the store's tables, each run as a command of its own.</summary>
   internal static readonly IReadOnlyList<string> SchemaCreationStatements =
   [
      $"""
       CREATE TABLE IF NOT EXISTS {Schema.TaggregateTable}
       (
           {Schema.Id}        UUID         NOT NULL PRIMARY KEY,
           {Schema.ClassName} VARCHAR({Schema.ClassNameLength}) NOT NULL,
           {Schema.Snapshot}  TEXT         NOT NULL
       )
       """,
      $"CREATE SEQUENCE IF NOT EXISTS {Schema.Ownership} AS bigint CACHE 1",
      $"""
       CREATE OR REPLACE FUNCTION WriteMemoryImageRow(expectedGeneration bigint, rowId uuid, rowClass text, rowSnapshot text)
       RETURNS void LANGUAGE plpgsql AS $write$
       BEGIN
          IF expectedGeneration IS NOT NULL THEN
             PERFORM pg_advisory_xact_lock_shared({AdmissionLockKey});
             IF (SELECT last_value FROM {Schema.Ownership}) <> expectedGeneration THEN
                RAISE EXCEPTION '{Schema.OwnershipLost}';
             END IF;
          END IF;

          IF rowClass IS NOT NULL THEN
             INSERT INTO {Schema.TaggregateTable} ({Schema.Id}, {Schema.ClassName}, {Schema.Snapshot})
             VALUES (rowId, rowClass, rowSnapshot)
             ON CONFLICT ({Schema.Id}) DO UPDATE SET {Schema.ClassName} = EXCLUDED.{Schema.ClassName},
                                                      {Schema.Snapshot} = EXCLUDED.{Schema.Snapshot};
          ELSIF rowId IS NOT NULL THEN
             DELETE FROM {Schema.TaggregateTable} WHERE {Schema.Id} = rowId;
          END IF;
       END;
       $write$
       """
   ];
}
