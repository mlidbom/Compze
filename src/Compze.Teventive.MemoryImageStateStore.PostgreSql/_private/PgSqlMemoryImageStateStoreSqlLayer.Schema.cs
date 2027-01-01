using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.PostgreSql._private;

partial class PgSqlMemoryImageStateStoreSqlLayer
{
   ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which PostgreSQL<br/>
   /// computes as it writes the row. Through a function of its own, declared immutable: a generated column takes only immutable functions,<br/>
   /// and <c>convert_to</c>, which gives the text's UTF-8 bytes to hash, is declared stable, though it gives the same bytes every time.</summary>
   const string SnapshotHashColumn = $"{Schema.SnapshotHash} BYTEA GENERATED ALWAYS AS (MemoryImageSnapshotHash({Schema.Snapshot})) STORED";

   const string VersionColumn = $"{Schema.Version} INTEGER NOT NULL DEFAULT {Schema.InitialVersion}";

   ///<summary>Adds the version's column to a table created before rows held the version.</summary>
   ///<remarks>Checks for the column first, since <c>ALTER TABLE</c> locks the table against every other use even when<br/>
   /// <c>ADD COLUMN IF NOT EXISTS</c> finds the column there, so each start would wait for the units of work that write it.</remarks>
   //todo: Remove this statement once Cloyt's databases have the column: see the todo in MsSqlMemoryImageStateStoreSqlLayer.Schema.cs.
   //   Also remove the WriteMemoryImageRow overload without a version, which those databases then still have and nothing calls.
   const string AddMissingVersionColumnStatement =
      $"""
       DO $add$
       BEGIN
          IF NOT EXISTS (SELECT 1 FROM pg_attribute
                         WHERE attrelid = '{Schema.TaggregateTable}'::regclass AND attname = lower('{Schema.Version}') AND NOT attisdropped) THEN
             ALTER TABLE {Schema.TaggregateTable} ADD COLUMN {VersionColumn};
          END IF;
       END;
       $add$
       """;

   ///<summary>The statements that create the store's tables, each run as a command of its own.</summary>
   ///<remarks>WriteMemoryImageRow had no parameter for the version before rows held it. A database that was used then has that function<br/>
   /// too, as another overload, and keeps it: a process running the earlier version of Compze until this one takes over still calls it.</remarks>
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
           {VersionColumn},
           {Schema.Snapshot}  TEXT         NOT NULL,
           {SnapshotHashColumn}
       )
       """,
      AddMissingVersionColumnStatement,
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
