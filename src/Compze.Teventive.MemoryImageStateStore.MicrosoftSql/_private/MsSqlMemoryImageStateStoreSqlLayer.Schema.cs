using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MicrosoftSql._private;

partial class MsSqlMemoryImageStateStoreSqlLayer
{
   ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which SQL Server<br/>
   /// computes as it writes the row: of the snapshot's text as it holds it, in UTF-16.</summary>
   const string SnapshotHashColumn = $"{Schema.SnapshotHash} AS CAST(HASHBYTES('SHA2_256', {Schema.Snapshot}) AS binary(32)) PERSISTED";

   internal static readonly string SchemaCreationSql =
      $"""

       IF NOT EXISTS(SELECT NAME FROM sys.tables WHERE name = '{Schema.TaggregateTable}')
           CREATE TABLE {Schema.TaggregateTable}
           (
               {Schema.Id}        uniqueidentifier NOT NULL,
               {Schema.ClassName} nvarchar({Schema.ClassNameLength}) NOT NULL,
               {Schema.Snapshot}  nvarchar(max)    NOT NULL,
               {SnapshotHashColumn},

               CONSTRAINT PK_{Schema.TaggregateTable} PRIMARY KEY CLUSTERED ({Schema.Id})
           );

       -- A table created before the hash existed gets it here, and SQL Server computes it for every row it holds.
       IF COL_LENGTH('{Schema.TaggregateTable}', '{Schema.SnapshotHash}') IS NULL
           ALTER TABLE {Schema.TaggregateTable} ADD {SnapshotHashColumn};

       IF OBJECT_ID('{Schema.Ownership}', 'U') IS NULL
          CREATE TABLE {Schema.Ownership} (Slot int PRIMARY KEY CHECK (Slot = 1), {Schema.Generation} bigint NOT NULL);

       """;
}
