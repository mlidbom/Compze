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
       CREATE OR REPLACE FUNCTION WriteMemoryImageRows(expectedGeneration bigint, savedIds uuid[], classNames text[], snapshots text[], deletedIds uuid[])
       RETURNS void LANGUAGE plpgsql AS $write$
       BEGIN
          PERFORM pg_advisory_xact_lock_shared({AdmissionLockKey});
          IF (SELECT last_value FROM {Schema.Ownership}) <> expectedGeneration THEN
             RAISE EXCEPTION '{Schema.OwnershipLost}';
          END IF;

          IF cardinality(savedIds) > 0 THEN
             INSERT INTO {Schema.TaggregateTable} ({Schema.Id}, {Schema.ClassName}, {Schema.Snapshot})
             SELECT * FROM unnest(savedIds, classNames, snapshots)
             ON CONFLICT ({Schema.Id}) DO UPDATE SET {Schema.ClassName} = EXCLUDED.{Schema.ClassName},
                                                      {Schema.Snapshot} = EXCLUDED.{Schema.Snapshot};
          END IF;
          IF cardinality(deletedIds) > 0 THEN
             DELETE FROM {Schema.TaggregateTable} WHERE {Schema.Id} = ANY(deletedIds);
          END IF;
       END;
       $write$
       """
   ];
}
