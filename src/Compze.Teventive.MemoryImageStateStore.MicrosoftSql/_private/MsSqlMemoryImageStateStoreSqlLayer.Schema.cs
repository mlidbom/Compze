using Schema = Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.IMemoryImageStateStoreSqlLayer.TableSchemaStrings;

namespace Compze.Teventive.MemoryImageStateStore.MicrosoftSql._private;

partial class MsSqlMemoryImageStateStoreSqlLayer
{
   ///<summary>The column of each row's <see cref="Compze.Teventive.MemoryImageStateStore._internal.SqlLayer.SnapshotHash"/>, which SQL Server<br/>
   /// computes as it writes the row: of the snapshot's text as it holds it, in UTF-16.</summary>
   const string SnapshotHashColumn = $"{Schema.SnapshotHash} AS CAST(HASHBYTES('SHA2_256', {Schema.Snapshot}) AS binary(32)) PERSISTED";

   const string VersionColumn = $"{Schema.Version} int NOT NULL CONSTRAINT DF_{Schema.TaggregateTable}_{Schema.Version} DEFAULT {Schema.InitialVersion}";

   //todo: Remove the statement that adds the version's column to a table without it, and the specifications of tables created before rows
   //   held the version, once Cloyt's databases have the column (the user, 2027-01-01): no other consumer stores taggregates in tables.
   internal static readonly string SchemaCreationSql =
      $"""

       IF NOT EXISTS(SELECT NAME FROM sys.tables WHERE name = '{Schema.TaggregateTable}')
           CREATE TABLE {Schema.TaggregateTable}
           (
               {Schema.Id}        uniqueidentifier NOT NULL,
               {Schema.TypeId} nvarchar({Schema.TypeIdLength}) NOT NULL,
               {VersionColumn},
               {Schema.Snapshot}  nvarchar(max)    NOT NULL,
               {SnapshotHashColumn},

               CONSTRAINT PK_{Schema.TaggregateTable} PRIMARY KEY CLUSTERED ({Schema.Id})
           );

       -- A table created before rows held the version gets the column here.
       IF COL_LENGTH('{Schema.TaggregateTable}', '{Schema.Version}') IS NULL
           ALTER TABLE {Schema.TaggregateTable} ADD {VersionColumn};

       IF OBJECT_ID('{Schema.Ownership}', 'U') IS NULL
          CREATE TABLE {Schema.Ownership} (Slot int PRIMARY KEY CHECK (Slot = 1), {Schema.Generation} bigint NOT NULL);

       """;
}
