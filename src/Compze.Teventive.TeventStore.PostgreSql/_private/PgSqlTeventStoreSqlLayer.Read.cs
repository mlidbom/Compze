using System.Transactions;
using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Threading.Tasks;
using Compze.Internals.Sql.Common.Commands;
using Compze.Tessaging;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.Internals.TypeIdentifiers.Interning;
using Npgsql;
using NpgsqlTypes;
using Tevent = Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.TeventTableSchemaStrings;
using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Internals.Sql.PostgreSql.Schema;

namespace Compze.Teventive.TeventStore.PostgreSql._private;

partial class PgSqlTeventStoreSqlLayer(PgSqlTeventStoreConnectionManager connectionManager, PgSqlSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner) : ITeventStoreSqlLayer
{
   readonly PgSqlTeventStoreConnectionManager _connectionManager = connectionManager;
   readonly PgSqlSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly ITypeIdInterner _typeIdInterner = typeIdInterner;

   static string CreateSelectClause() => InternalSelect();

   const string WriteLockHint = "FOR UPDATE";

   static string CreateLockHint(bool takeWriteLock) => takeWriteLock ? WriteLockHint : "";

   static string InternalSelect(int? top = null)
   {
      var topClause = top.HasValue ? $"TOP {top.Value} " : "";

      return $"""

              SELECT {topClause} 
              {Tevent.TeventType}, {Tevent.Tevent}, {Tevent.TaggregateId}, {Tevent.EffectiveVersion}, {Tevent.TeventId}, {Tevent.UtcTimeStamp}, {Tevent.InsertionOrder}, {Tevent.TargetTevent}, {Tevent.RefactoringType}, {Tevent.InsertedVersion}, cast({Tevent.ReadOrder} as varchar) as CharEffectiveOrder --The as is required, or Postgre sorts by this column when we ask it to sort by EffectiveOrder.
              FROM {Tevent.TableName}
              """;
   }

   // The TeventType column holds an interned int. We read it raw here and resolve it to the canonical type string
   // in ToDataRow AFTER the reader has closed — resolving during the read could open a second connection on a
   // cache miss while this reader is held.
   static (int TeventTypeId, string Json, TessageId TeventId, int Version, EntityId TaggregateId, DateTime UtcTimeStamp, TaggregateTeventStorageInformation Storage) ReadRawDataRow(NpgsqlDataReader teventReader) => (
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
                  RefactoringInformation = (teventReader.IsDBNull(7) ? (Guid?)null : teventReader.GetGuid(7), teventReader[8] as short?)switch
                  {
                     (null, null) => null,
                     // ReSharper disable PatternAlwaysOfType
                     (Guid targetTevent, short type) => new TaggregateTeventRefactoringInformation(new TessageId(targetTevent), (TaggregateTeventRefactoringType)type),
                     // ReSharper restore PatternAlwaysOfType
                     (_, _) => throw new Exception("Should not be possible to get here")
                  }
               }
   );

   TeventDataRow ToDataRow((int TeventTypeId, string Json, TessageId TeventId, int Version, EntityId TaggregateId, DateTime UtcTimeStamp, TaggregateTeventStorageInformation Storage) raw) =>
      new(_typeIdInterner.GetTypeId(raw.TeventTypeId), raw.Json, raw.TeventId, raw.Version, raw.TaggregateId, raw.UtcTimeStamp, raw.Storage);

   public IReadOnlyList<TeventDataRow> GetTaggregateHistory(EntityId taggregateId, int afterInsertedVersion = 0)
   {
      var raw = _connectionManager.ReadRows(suppressTransactionWarning: true,
                                              command => ConfigureHistoryCommand(command, taggregateId, afterInsertedVersion).PrepareStatement(),
                                              ReadRawDataRow);
      return GetRowsAfterInsertedVersion(afterInsertedVersion, raw);
   }

   ///<summary>Reads the history of <paramref name="taggregateId"/> after taking its lock: in the transaction, on its connection.</summary>
   public IReadOnlyList<TeventDataRow> GetTaggregateHistoryForUpdate(EntityId taggregateId, int afterInsertedVersion, CancellationToken cancellationToken)
   {
      TakeTaggregateLock(taggregateId, cancellationToken);

      var raw = _connectionManager.ReadRows(command => ConfigureHistoryCommand(command, taggregateId, afterInsertedVersion).PrepareStatement(),
                                            ReadRawDataRow,
                                              cancellationToken);
      return GetRowsAfterInsertedVersion(afterInsertedVersion, raw);
   }

   ///<summary>As <see cref="GetTaggregateHistoryForUpdate"/>, waiting for the lock without blocking a thread.</summary>
   public async Task<IReadOnlyList<TeventDataRow>> GetTaggregateHistoryForUpdateAsync(EntityId taggregateId, int afterInsertedVersion, CancellationToken cancellationToken)
   {
      await TakeTaggregateLockAsync(taggregateId, cancellationToken).caf();

      var raw = await _connectionManager.ReadRowsAsync(async command => await ConfigureHistoryCommand(command, taggregateId, afterInsertedVersion).PrepareStatementAsync(cancellationToken).caf(),
                                                       ReadRawDataRow,
                                                       cancellationToken).caf();
      return GetRowsAfterInsertedVersion(afterInsertedVersion, raw);
   }

   ///<summary>Takes the taggregate's lock for the transaction: an advisory lock on its id, which PostgreSQL holds until the transaction<br/>
   /// commits or rolls back, blocking other transactions that request the same lock.</summary>
   ///<remarks>The read of the history after it, in the same transaction, sees every tevent committed before the read began, those of the<br/>
   /// lock's previous holder included: at <see cref="IsolationLevel.ReadCommitted"/>, the isolation level of a unit of work's transaction,<br/>
   /// each statement reads what was committed when it began. See <see cref="AssertReadCommittedIsolation"/> for higher levels.</remarks>
   void TakeTaggregateLock(EntityId taggregateId, CancellationToken cancellationToken)
   {
      AssertReadCommittedIsolation();
      _connectionManager.UseCommand(command => ConfigureTaggregateLockCommand(command, taggregateId).PrepareStatement().ExecuteNonQuery(), cancellationToken);
   }

   ///<summary>As <see cref="TakeTaggregateLock"/>, waiting for the lock without blocking a thread.</summary>
   async Task TakeTaggregateLockAsync(EntityId taggregateId, CancellationToken cancellationToken)
   {
      AssertReadCommittedIsolation();
      await _connectionManager.UseCommandAsync(command => ConfigureTaggregateLockCommand(command, taggregateId).ExecutePreparedNonQueryAsync(cancellationToken), cancellationToken).caf();
   }

   ///<summary>Asserts that the ambient transaction, if there is one, is at <see cref="IsolationLevel.ReadCommitted"/>, as a unit of work's is.</summary>
   ///<remarks>At a higher isolation level, a transaction reads the database as it was when its first statement began, which may be before<br/>
   /// the lock's previous holder committed. Its read after the lock would then miss the tevents that holder added. Until 2026-03-16, units<br/>
   /// of work ran at <see cref="IsolationLevel.Serializable"/>, and their reads for update failed with serialization failures; this store<br/>
   /// read the history outside the transaction, on a second connection, for that reason.</remarks>
   static void AssertReadCommittedIsolation() =>
      Contract.State.Assert(Transaction.Current is not {} transaction || transaction.IsolationLevel == IsolationLevel.ReadCommitted,
                            $"The PostgreSQL tevent store gets a taggregate for update only in a transaction at {IsolationLevel.ReadCommitted}, as a unit of work's is, and this one is at {Transaction.Current!.IsolationLevel}. "
                                + $"At a higher isolation level, a transaction reads the database as it was when its first statement began, which may be before the unit of work that held the taggregate's lock committed: its read would miss the tevents that unit of work added.");

   static NpgsqlCommand ConfigureTaggregateLockCommand(NpgsqlCommand command, EntityId taggregateId) =>
      command.SetCommandText($"SELECT pg_advisory_xact_lock(hashtext(cast(@{Tevent.TaggregateId} as text)));")
             .AddParameter(Tevent.TaggregateId, taggregateId.Value);

   static NpgsqlCommand ConfigureHistoryCommand(NpgsqlCommand command, EntityId taggregateId, int afterInsertedVersion) =>
      command.SetCommandText($"""


                             {CreateSelectClause()}
                             WHERE {Tevent.TaggregateId} = @{Tevent.TaggregateId}
                                 AND {Tevent.InsertedVersion} >= @CachedVersion
                                 AND {Tevent.EffectiveVersion} > 0
                             ORDER BY {Tevent.ReadOrder} ASC;

                             """)
             .AddParameter(Tevent.TaggregateId, taggregateId.Value)
             .AddParameter("CachedVersion", afterInsertedVersion);

   IReadOnlyList<TeventDataRow> GetRowsAfterInsertedVersion(int afterInsertedVersion, IEnumerable<(int TeventTypeId, string Json, TessageId TeventId, int Version, EntityId TaggregateId, DateTime UtcTimeStamp, TaggregateTeventStorageInformation Storage)> raw) =>
      [..raw.SkipWhile(it => it.Storage.InsertedVersion <= afterInsertedVersion).Select(ToDataRow)];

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
                                                                   .AddParameter(Tevent.ReadOrder, NpgsqlDbType.Varchar, lastReadTeventReadOrder.ToString())
                                                                   .PrepareStatement();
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
                                                                                      """)
                                                                     .PrepareStatement(),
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
                                                                                      """)
                                                                     .PrepareStatement(),
                                                    reader => (TaggregateId: new EntityId(reader.GetGuid(0)), TeventTypeId: reader.GetInt32(1)));
      return [..raw.Select(it => new TaggregateTeventTypeRow(it.TaggregateId, _typeIdInterner.GetTypeId(it.TeventTypeId)))];
   }
}
