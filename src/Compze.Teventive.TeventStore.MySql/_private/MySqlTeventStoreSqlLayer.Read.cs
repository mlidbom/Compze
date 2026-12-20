using Compze.Abstractions;
using Compze.Threading.Tasks;
using Compze.Internals.Sql.Common.Commands;
using Compze.Tessaging;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.Internals.TypeIdentifiers.Interning;
using MySqlConnector;
using Tevent = Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.TeventTableSchemaStrings;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Internals.Sql.MySql.Schema;

namespace Compze.Teventive.TeventStore.MySql._private;

partial class MySqlTeventStoreSqlLayer(MySqlTeventStoreConnectionManager connectionManager, MySqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner) : ITeventStoreSqlLayer
{
   readonly MySqlTeventStoreConnectionManager _connectionManager = connectionManager;
   readonly MySqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly ITypeIdInterner _typeIdInterner = typeIdInterner;

   static string CreateSelectClause() => InternalSelect();

   ///<summary>A read for update reads with FOR UPDATE, a locking read, which sees the latest committed tevents whatever snapshot the<br/>
   /// transaction's earlier reads have at REPEATABLE READ. The lock that serializes the units of work is the taggregate's row in the lock<br/>
   /// table, <see cref="TakeTaggregateLock"/>: FOR UPDATE locks no row of a taggregate with no history.</summary>
   static string CreateLockHint(bool takeWriteLock) => takeWriteLock ? "FOR UPDATE" : "";

   ///<summary>Takes the taggregate's lock for the transaction: its row in the lock table, inserted if it has none. InnoDB holds the row's<br/>
   /// lock until the transaction commits or rolls back, at any isolation level, and a concurrent transaction requesting the same lock waits. A<br/>
   /// unit of work that finds no taggregate for update prevents another from adding it until the unit of work completes, as SQL Server's<br/>
   /// application lock and PostgreSQL's advisory lock on the id do. The table retains one row per id ever locked for update.</summary>
   void TakeTaggregateLock(EntityId taggregateId, CancellationToken cancellationToken) =>
      _connectionManager.UseCommand(command => ConfigureTaggregateLockCommand(command, taggregateId).ExecuteNonQuery(), cancellationToken);

   ///<summary>As <see cref="TakeTaggregateLock"/>, waiting for the lock without blocking a thread.</summary>
   async Task TakeTaggregateLockAsync(EntityId taggregateId, CancellationToken cancellationToken) =>
      await _connectionManager.UseCommandAsync(command => ConfigureTaggregateLockCommand(command, taggregateId).ExecuteNonQueryAsync(cancellationToken), cancellationToken).caf();

   static MySqlCommand ConfigureTaggregateLockCommand(MySqlCommand command, EntityId taggregateId) =>
      command.SetCommandText($"INSERT INTO {TaggregateLockTableName} ({Tevent.TaggregateId}) VALUES (@{Tevent.TaggregateId}) ON DUPLICATE KEY UPDATE {Tevent.TaggregateId} = {Tevent.TaggregateId};")
             .AddParameter(Tevent.TaggregateId, taggregateId.Value);
   // ReSharper disable once UnusedParameter.Local
   static string InternalSelect(int? top = null)
   {
      var topClause = top.HasValue ? $"TOP {top.Value} " : "";
      //var lockHint = takeWriteLock ? "With(UPDLOCK, READCOMMITTED, ROWLOCK)" : "With(READCOMMITTED, ROWLOCK)";
      const string lockHint = "";

      return $"""

              SELECT {topClause} 
              {Tevent.TeventType}, {Tevent.Tevent}, {Tevent.TaggregateId}, {Tevent.EffectiveVersion}, {Tevent.TeventId}, {Tevent.UtcTimeStamp}, {Tevent.InsertionOrder}, {Tevent.TargetTevent}, {Tevent.RefactoringType}, {Tevent.InsertedVersion}, cast({Tevent.ReadOrder} as char(39))
              FROM {Tevent.TableName} {lockHint} 
              """;
   }

   // The TeventType column holds an interned int. We read it raw here and resolve it to the canonical type string
   // in ToDataRow AFTER the reader has closed — resolving during the read could open a second connection on a
   // cache miss while this reader is held.
   static (int TeventTypeId, string Json, TessageId TeventId, int Version, EntityId TaggregateId, DateTime UtcTimeStamp, TaggregateTeventStorageInformation Storage) ReadRawDataRow(MySqlDataReader teventReader) => (
      TeventTypeId: teventReader.GetInt32(0),
      Json: teventReader.GetString(1),
      TeventId: new TessageId(teventReader.GetGuid(4)),
      Version: teventReader.GetInt32(3),
      TaggregateId: new EntityId(teventReader.GetGuid(2)),
      //Without this the datetime will be DateTimeKind.Unspecified and will not convert correctly into Local time....
      UtcTimeStamp: DateTime.SpecifyKind(teventReader.GetDateTime(5), DateTimeKind.Utc),
      Storage: new TaggregateTeventStorageInformation
               {
                  ReadOrder = ReadOrder.Parse(teventReader.GetString(10)),
                  InsertedVersion = teventReader.GetInt32(9),
                  EffectiveVersion = teventReader.GetInt32(3),
                  RefactoringInformation = (teventReader[7] as Guid?, teventReader[8] as sbyte?)switch
                  {
                     (null, null) => null,
                     // ReSharper disable PatternAlwaysOfType
                     (Guid targetTevent, sbyte type) => new TaggregateTeventRefactoringInformation(new TessageId(targetTevent), (TaggregateTeventRefactoringType)type),
                     // ReSharper restore PatternAlwaysOfType
                     _ => throw new Exception("Should not be possible to get here")
                  }
               }
   );

   TeventDataRow ToDataRow((int TeventTypeId, string Json, TessageId TeventId, int Version, EntityId TaggregateId, DateTime UtcTimeStamp, TaggregateTeventStorageInformation Storage) raw) =>
      new(_typeIdInterner.GetTypeId(raw.TeventTypeId), raw.Json, raw.TeventId, raw.Version, raw.TaggregateId, raw.UtcTimeStamp, raw.Storage);

   public IReadOnlyList<TeventDataRow> GetTaggregateHistory(EntityId taggregateId, int afterInsertedVersion = 0)
   {
      var raw = _connectionManager.ReadRows(suppressTransactionWarning: true,
                                              command => ConfigureHistoryCommand(command, taggregateId, takeWriteLock: false, afterInsertedVersion),
                                              ReadRawDataRow);
      return GetRowsAfterInsertedVersion(afterInsertedVersion, raw);
   }

   public IReadOnlyList<TeventDataRow> GetTaggregateHistoryForUpdate(EntityId taggregateId, int afterInsertedVersion, CancellationToken cancellationToken)
   {
      TakeTaggregateLock(taggregateId, cancellationToken);

      var raw = _connectionManager.ReadRows(command => ConfigureHistoryCommand(command, taggregateId, takeWriteLock: true, afterInsertedVersion),
                                            ReadRawDataRow,
                                              cancellationToken);
      return GetRowsAfterInsertedVersion(afterInsertedVersion, raw);
   }

   public async Task<IReadOnlyList<TeventDataRow>> GetTaggregateHistoryForUpdateAsync(EntityId taggregateId, int afterInsertedVersion, CancellationToken cancellationToken)
   {
      await TakeTaggregateLockAsync(taggregateId, cancellationToken).caf();

      var raw = await _connectionManager.ReadRowsAsync(command => ConfigureHistoryCommand(command, taggregateId, takeWriteLock: true, afterInsertedVersion),
                                                       ReadRawDataRow, cancellationToken).caf();
      return GetRowsAfterInsertedVersion(afterInsertedVersion, raw);
   }

   static MySqlCommand ConfigureHistoryCommand(MySqlCommand command, EntityId taggregateId, bool takeWriteLock, int afterInsertedVersion) =>
      command.SetCommandText($"""

                             {CreateSelectClause()}
                             WHERE {Tevent.TaggregateId} = @{Tevent.TaggregateId}
                                 AND {Tevent.InsertedVersion} >= @CachedVersion
                                 AND {Tevent.EffectiveVersion} > 0
                             ORDER BY {Tevent.ReadOrder} ASC
                             {CreateLockHint(takeWriteLock)}
                             """)
             .AddParameter(Tevent.TaggregateId, taggregateId.Value)
             .AddParameter("CachedVersion", afterInsertedVersion);

   IReadOnlyList<TeventDataRow> GetRowsAfterInsertedVersion(int afterInsertedVersion, IEnumerable<(int TeventTypeId, string Json, TessageId TeventId, int Version, EntityId TaggregateId, DateTime UtcTimeStamp, TaggregateTeventStorageInformation Storage)> raw) =>
      [..raw.SkipWhile(row => row.Storage.InsertedVersion <= afterInsertedVersion).Select(ToDataRow)];

   public IEnumerable<TeventDataRow> StreamTevents(int batchSize)
   {
      ReadOrder lastReadTeventReadOrder = default;
      int batchRowCount;
      do
      {
         var historyData = _connectionManager.ReadRows(suppressTransactionWarning: true,
                                                         command =>
                                                         {
                                                            var commandText = $"""

                                                                               {CreateSelectClause()} 
                                                                               WHERE {Tevent.ReadOrder}  > CAST(@{Tevent.ReadOrder} AS {Tevent.ReadOrderType})
                                                                                   AND {Tevent.EffectiveVersion} > 0
                                                                               ORDER BY {Tevent.ReadOrder} ASC
                                                                               LIMIT {batchSize}
                                                                               """;
                                                            command.SetCommandText(commandText)
                                                                   .AddParameter(Tevent.ReadOrder, MySqlDbType.String, lastReadTeventReadOrder.ToString());
                                                         },
                                                         ReadRawDataRow).Select(ToDataRow).ToList();
         if(historyData.Any())
         {
            lastReadTeventReadOrder = historyData[^1].StorageInformation.ReadOrder!.Value;
         }

         //We do not yield while reading from the reader since that may cause code to run that will cause another sql call into the same connection. Something that throws an exception unless you use an unusual and non-recommended connection string setting.
         foreach(var teventDataRow in historyData)
         {
            yield return teventDataRow;
         }

         batchRowCount = historyData.Count;
      } while(!(batchRowCount < batchSize));
   }

   public IReadOnlyList<TaggregateTeventTypeRow> ListTaggregateIdsInCreationOrder()
   {
      var raw = _connectionManager.ReadRows(suppressTransactionWarning: true,
                                                    command => command.SetCommandText($"""

                                                                                      SELECT {Tevent.TaggregateId}, {Tevent.TeventType}
                                                                                      FROM {Tevent.TableName}
                                                                                      WHERE {Tevent.EffectiveVersion} = 1
                                                                                      ORDER BY {Tevent.ReadOrder} ASC
                                                                                      """),
                                                    reader => (TaggregateId: new EntityId(reader.GetGuid(0)), TeventTypeId: reader.GetInt32(1)));
      return [..raw.Select(it => new TaggregateTeventTypeRow(it.TaggregateId, _typeIdInterner.GetTypeId(it.TeventTypeId)))];
   }

   public IReadOnlyList<TaggregateTeventTypeRow> ListLastTeventsByTaggregate()
   {
      var raw = _connectionManager.ReadRows(suppressTransactionWarning: true,
                                                    command => command.SetCommandText($"""

                                                                                      SELECT lastRow.{Tevent.TaggregateId}, lastRow.{Tevent.TeventType}
                                                                                      FROM {Tevent.TableName} lastRow
                                                                                      INNER JOIN (SELECT {Tevent.TaggregateId}, MAX({Tevent.EffectiveVersion}) AS LastVersion
                                                                                                  FROM {Tevent.TableName}
                                                                                                  GROUP BY {Tevent.TaggregateId}) lastVersions
                                                                                              ON lastVersions.{Tevent.TaggregateId} = lastRow.{Tevent.TaggregateId}
                                                                                             AND lastVersions.LastVersion = lastRow.{Tevent.EffectiveVersion}
                                                                                      """),
                                                    reader => (TaggregateId: new EntityId(reader.GetGuid(0)), TeventTypeId: reader.GetInt32(1)));
      return [..raw.Select(it => new TaggregateTeventTypeRow(it.TaggregateId, _typeIdInterner.GetTypeId(it.TeventTypeId)))];
   }
}
