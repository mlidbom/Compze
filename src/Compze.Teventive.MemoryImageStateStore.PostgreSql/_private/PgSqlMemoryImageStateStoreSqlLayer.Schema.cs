using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.PostgreSql._private;

partial class PgSqlMemoryImageStateStoreSqlLayer
{
   ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which PostgreSQL<br/>
   /// computes as it writes the row. Through a function of its own, declared immutable: a generated column takes only immutable functions,<br/>
   /// and <c>convert_to</c>, which gives the text's UTF-8 bytes to hash, is declared stable, though it gives the same bytes every time.</summary>
   const string SnapshotHashColumn = $"{Schema.SnapshotHash} BYTEA GENERATED ALWAYS AS (MemoryImageSnapshotHash({Schema.Snapshot})) STORED";

   ///<summary>The statements that create the store's tables, each run as a command of its own.</summary>
   internal static readonly IReadOnlyList<string> SchemaCreationStatements =
   [
      """
      CREATE OR REPLACE FUNCTION MemoryImageSnapshotHash(snapshot text) RETURNS bytea
      LANGUAGE sql IMMUTABLE PARALLEL SAFE AS $hash$ SELECT sha256(convert_to(snapshot, 'UTF8')) $hash$
      """,
      $"""
       CREATE TABLE IF NOT EXISTS {Schema.TaggregateTable}
       (
           {Schema.Id}        UUID         NOT NULL PRIMARY KEY,
           {Schema.TypeId} VARCHAR({Schema.TypeIdLength}) NOT NULL,
           {Schema.Version}   INTEGER      NOT NULL DEFAULT {Schema.InitialVersion},
           {Schema.Snapshot}  TEXT         NOT NULL,
           {SnapshotHashColumn}
       )
       """,
      $"CREATE SEQUENCE IF NOT EXISTS {Schema.Ownership} AS bigint CACHE 1",
      $"""
       CREATE OR REPLACE FUNCTION WriteMemoryImageRow(expectedGeneration bigint, rowId uuid, rowClass text, rowVersion integer, rowSnapshot text)
       RETURNS void LANGUAGE plpgsql AS $write$
       BEGIN
          IF expectedGeneration IS NOT NULL THEN
             PERFORM pg_advisory_xact_lock_shared({AdmissionLockKey});
             IF (SELECT last_value FROM {Schema.Ownership}) <> expectedGeneration THEN
                RAISE EXCEPTION '{Schema.OwnershipLost}';
             END IF;
          END IF;

          IF rowClass IS NOT NULL THEN
             INSERT INTO {Schema.TaggregateTable} ({Schema.Id}, {Schema.TypeId}, {Schema.Version}, {Schema.Snapshot})
             VALUES (rowId, rowClass, rowVersion, rowSnapshot)
             ON CONFLICT ({Schema.Id}) DO UPDATE SET {Schema.TypeId} = EXCLUDED.{Schema.TypeId},
                                                      {Schema.Version} = EXCLUDED.{Schema.Version},
                                                      {Schema.Snapshot} = EXCLUDED.{Schema.Snapshot};
          ELSIF rowId IS NOT NULL THEN
             DELETE FROM {Schema.TaggregateTable} WHERE {Schema.Id} = rowId;
          END IF;
       END;
       $write$
       """
   ];
}
