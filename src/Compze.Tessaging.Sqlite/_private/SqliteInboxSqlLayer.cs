using Compze.Tessaging.Endpoints;
using Compze.Contracts;
using Compze.Sql.Common._internal;
using Compze.Sql.Sqlite._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.Transport;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using TessageTable =  Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;
using Admissions = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxDeliveryStreamAdmissionsSchemaStrings;
using Compze.Tessaging._private.SqlLayer;

namespace Compze.Tessaging.Sqlite._private;

partial class SqliteInboxSqlLayer(ISqliteConnectionPool connectionFactory, SqliteSqlLayerSchemaManager schemaManager, ITypeIdInterner typeIdInterner, EndpointTableSet tables) : ITessagingSqlLayer.IInboxSqlLayer
{
   readonly ISqliteConnectionPool _connectionFactory = connectionFactory;
   readonly SqliteSqlLayerSchemaManager _schemaManager = schemaManager;
   readonly ITypeIdInterner _typeIdInterner = typeIdInterner;
   readonly EndpointTableSet _tables = tables;
   readonly InboxTessageTypes _tessageTypes = new();

   public async Task<ITessagingSqlLayer.SaveTessageResult> SaveTessageAsync(TessageId tessageId, TypeId typeId, string serializedTessage, DeliveryStreamPosition deliveryStreamPosition)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      var internedTypeId = _typeIdInterner.GetOrInternId(typeId);
      //Admission and registration are one atomic act: the high-water mark advance and the tessage row commit together,
      //so no crash or race can admit a tessage without registering it, or register one out of stream order.
      return await TransactionScopeCe.ExecuteAsync(async () =>
      {
         if(!await TryAdvanceAdmissionHighWaterMarkAsync(deliveryStreamPosition).caf())
            //One position in the stream is one tessage, so at or below the mark means this very tessage was admitted
            //already - a redelivery to acknowledge. Above it, its declared predecessor has not been admitted: refuse.
            return deliveryStreamPosition.SequenceNumber <= await GetLastAdmittedSequenceNumberAsync(deliveryStreamPosition.SenderEndpointId).caf()
                      ? ITessagingSqlLayer.SaveTessageResult.Duplicate
                      : ITessagingSqlLayer.SaveTessageResult.RefusedAwaitingItsPredecessor;

         await InsertTheTessagesRowAsync(tessageId, internedTypeId, deliveryStreamPosition.SenderEndpointId, deliveryStreamPosition.SequenceNumber, serializedTessage).caf();

         return ITessagingSqlLayer.SaveTessageResult.NewTessage;
      }).caf();
   }

   public async Task OpenTheStreamToItselfAsync(EndpointId endpointId) =>
      await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        INSERT INTO {_tables.InboxDeliveryStreamAdmissions}
                                    ({Admissions.SenderEndpointId}, {Admissions.LastAdmittedSequenceNumber})
                             SELECT @{Admissions.SenderEndpointId}, 0
                        WHERE NOT EXISTS (SELECT 1 FROM {_tables.InboxDeliveryStreamAdmissions} WHERE {Admissions.SenderEndpointId} = @{Admissions.SenderEndpointId})

                        """)
                   .AddMediumTextParameter(Admissions.SenderEndpointId, endpointId.ToString())
                   .ExecuteNonQueryAsync().caf()).caf();

   public async Task SaveTessageSentToItselfAsync(TessageId tessageId, TypeId typeId, string serializedTessage, EndpointId endpointId)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      var internedTypeId = _typeIdInterner.GetOrInternId(typeId);
      //The advance and the tessage's row commit together. The advance's row lock is held to the end of the sender's
      //transaction, so the sends to the endpoint itself commit one after another, in the order of their sequence numbers.
      await TransactionScopeCe.ExecuteAsync(async () =>
      {
         var advanced = await _connectionFactory.UseCommandAsync(
            async command => await command
                      .SetCommandText(
                          $"""

                           UPDATE {_tables.InboxDeliveryStreamAdmissions}
                               SET {Admissions.LastAdmittedSequenceNumber} = {Admissions.LastAdmittedSequenceNumber} + 1
                           WHERE {Admissions.SenderEndpointId} = @{Admissions.SenderEndpointId}

                           """)
                      .AddMediumTextParameter(Admissions.SenderEndpointId, endpointId.ToString())
                      .ExecuteNonQueryAsync().caf()).caf();
         Contract.State.Assert(advanced == 1, () => $"The endpoint's stream to itself has no row in {_tables.InboxDeliveryStreamAdmissions}: the inbox opens it at its start, before it admits anything the endpoint sends itself.");

         var sequenceNumber = await GetLastAdmittedSequenceNumberAsync(endpointId).caf();
         await InsertTheTessagesRowAsync(tessageId, internedTypeId, endpointId, sequenceNumber, serializedTessage).caf();
      }).caf();
   }

   //The pair's admission gate: advance the high-water mark iff it equals the tessage's declared predecessor - the previous
   //stream member the sender's durable rows still name, so sender-side pruning holes are crossed exactly when real. Racing
   //same-pair admissions serialize on SQLite's per-database write lock; first contact - no row yet - requires a declared
   //predecessor of 0.
   async Task<bool> TryAdvanceAdmissionHighWaterMarkAsync(DeliveryStreamPosition position)
   {
      var advanced = await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.InboxDeliveryStreamAdmissions}
                            SET {Admissions.LastAdmittedSequenceNumber} = @{Admissions.LastAdmittedSequenceNumber}
                        WHERE {Admissions.SenderEndpointId} = @{Admissions.SenderEndpointId}
                            AND {Admissions.LastAdmittedSequenceNumber} = @PredecessorSequenceNumber

                        """)
                   .AddMediumTextParameter(Admissions.SenderEndpointId, position.SenderEndpointId.ToString())
                   .AddParameter(Admissions.LastAdmittedSequenceNumber, position.SequenceNumber)
                   .AddParameter("PredecessorSequenceNumber", position.PredecessorSequenceNumber)
                   .ExecuteNonQueryAsync().caf()).caf();
      if(advanced == 1) return true;

      var admittedAsFirstContact = await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        INSERT INTO {_tables.InboxDeliveryStreamAdmissions}
                                    ({Admissions.SenderEndpointId}, {Admissions.LastAdmittedSequenceNumber})
                             SELECT @{Admissions.SenderEndpointId}, @{Admissions.LastAdmittedSequenceNumber}
                        WHERE @PredecessorSequenceNumber = 0
                          AND NOT EXISTS (SELECT 1 FROM {_tables.InboxDeliveryStreamAdmissions} WHERE {Admissions.SenderEndpointId} = @{Admissions.SenderEndpointId})

                        """)
                   .AddMediumTextParameter(Admissions.SenderEndpointId, position.SenderEndpointId.ToString())
                   .AddParameter(Admissions.LastAdmittedSequenceNumber, position.SequenceNumber)
                   .AddParameter("PredecessorSequenceNumber", position.PredecessorSequenceNumber)
                   .ExecuteNonQueryAsync().caf()).caf();
      return admittedAsFirstContact == 1;
   }

   async Task InsertTheTessagesRowAsync(TessageId tessageId, int internedTypeId, EndpointId senderEndpointId, long sequenceNumber, string serializedTessage) =>
      await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        INSERT INTO {_tables.InboxTessages}
                                    ({TessageTable.TessageId},  {TessageTable.TypeId},  {TessageTable.SenderEndpointId},  {TessageTable.DeliveryStreamSequenceNumber},  {TessageTable.Body}, {TessageTable.Status})
                            VALUES (@{TessageTable.TessageId}, @{TessageTable.TypeId}, @{TessageTable.SenderEndpointId}, @{TessageTable.DeliveryStreamSequenceNumber}, @{TessageTable.Body}, {(int)InboxTessageStatus.UnHandled})

                        """)
                   .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString())
                   .AddParameter(TessageTable.TypeId, internedTypeId)
                   .AddMediumTextParameter(TessageTable.SenderEndpointId, senderEndpointId.ToString())
                   .AddParameter(TessageTable.DeliveryStreamSequenceNumber, sequenceNumber)
                   .AddMediumTextParameter(TessageTable.Body, serializedTessage)
                   .ExecuteNonQueryAsync().caf()).caf();

   async Task<long> GetLastAdmittedSequenceNumberAsync(EndpointId senderEndpointId) =>
      await _connectionFactory.UseCommandAsync(
         async command => (long)(await command
                   .SetCommandText(
                       $"""

                        SELECT COALESCE(MAX({Admissions.LastAdmittedSequenceNumber}), 0)
                        FROM {_tables.InboxDeliveryStreamAdmissions}
                        WHERE {Admissions.SenderEndpointId} = @{Admissions.SenderEndpointId}

                        """)
                   .AddMediumTextParameter(Admissions.SenderEndpointId, senderEndpointId.ToString())
                   .ExecuteScalarAsync().caf())!).caf();

   //SQLite has no row locks: the claim is a same-value write, whose enlistment takes the per-database write lock the
   //caller's ambient handling transaction then holds to its end - a racing claimant waits there and finds the status
   //changed. changes() counts matched rows even when the written value is unchanged, so 1 row means claimed.
   public async Task<bool> TryClaimForHandlingAsync(TessageId tessageId) =>
      1 == await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.InboxTessages}
                            SET {TessageTable.Status} = {TessageTable.Status}
                        WHERE {TessageTable.TessageId} = @{TessageTable.TessageId}
                            AND {TessageTable.Status} = {(int)InboxTessageStatus.UnHandled}

                        """)
                   .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString())
                   .ExecuteNonQueryAsync().caf()).caf();

   public async Task<IReadOnlyList<ITessagingSqlLayer.UnHandledTessage>> GetUnHandledTessagesAsync()
   {
      // The TypeId column holds an interned int. Resolve it to the canonical type string AFTER the reader has
      // closed — resolving during the read could open a second connection on a cache miss while the reader is held.
      var raw = await _connectionFactory.UseCommandAsync(
         async command =>
         {
            var rows = new List<(TessageId TessageId, EndpointId SenderEndpointId, int TypeId, string Body, int ExceptionCount, long FailingTimeMilliseconds)>();

            command.SetCommandText(
               $"""

                SELECT {TessageTable.TessageId}, {TessageTable.SenderEndpointId}, {TessageTable.TypeId}, {TessageTable.Body}, {TessageTable.ExceptionCount}, {TessageTable.FailingTimeMilliseconds}
                FROM {_tables.InboxTessages}
                WHERE {TessageTable.Status} = {(int)InboxTessageStatus.UnHandled}
                ORDER BY {TessageTable.GeneratedId} --Admission order: per pair this is stream order, so recovery re-establishes in-order handling.

                """);

            var reader = await command.ExecuteReaderAsync().caf();
            await using var _ = reader.caf();
            while(await reader.ReadAsync().caf())
            {
               rows.Add((new TessageId(reader.GetGuidFromString(0)),
                         new EndpointId(reader.GetGuidFromString(1)),
                         reader.GetInt32(2),
                         reader.GetString(3),
                         reader.GetInt32(4),
                         reader.GetInt64(5)));
            }

            return rows;
         }).caf();

      return [..raw.Select(row => new ITessagingSqlLayer.UnHandledTessage(
                              tessageId: row.TessageId,
                              senderEndpointId: row.SenderEndpointId,
                              typeId: _typeIdInterner.GetTypeId(row.TypeId),
                              serializedTessage: row.Body,
                              failedTries: row.ExceptionCount,
                              failingTime: TimeSpan.FromMilliseconds(row.FailingTimeMilliseconds)))];
   }

   public async Task<int> MarkAsSucceededAsync(TessageId tessageId)
   {
      return await _connectionFactory.UseCommandAsync(
         async command =>
            await command
              .SetCommandText(
                  $"""

                   UPDATE {_tables.InboxTessages}
                       SET {TessageTable.Status} = {(int)InboxTessageStatus.Succeeded}
                   WHERE {TessageTable.TessageId} = @{TessageTable.TessageId}
                       AND {TessageTable.Status} = {(int)InboxTessageStatus.UnHandled}

                   """)
              .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString())
              .ExecuteNonQueryAsync().caf()).caf();
   }

   public async Task<int> RecordFailedTryAsync(TessageId tessageId, string exceptionStackTrace, string exceptionMessage, string exceptionType, TimeSpan failingTime)
   {
      return await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.InboxTessages}
                            SET {TessageTable.ExceptionCount} = {TessageTable.ExceptionCount} + 1,
                                {TessageTable.ExceptionType} = @{TessageTable.ExceptionType},
                                {TessageTable.ExceptionStackTrace} = @{TessageTable.ExceptionStackTrace},
                                {TessageTable.ExceptionMessage} = @{TessageTable.ExceptionMessage},
                                {TessageTable.FailingTimeMilliseconds} = @{TessageTable.FailingTimeMilliseconds}

                        WHERE {TessageTable.TessageId} = @{TessageTable.TessageId} AND {TessageTable.Status} = {(int)InboxTessageStatus.UnHandled}

                        """)
                   .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString())
                   .AddMediumTextParameter(TessageTable.ExceptionStackTrace, exceptionStackTrace)
                   .AddMediumTextParameter(TessageTable.ExceptionMessage, exceptionMessage)
                   .AddMediumTextParameter(TessageTable.ExceptionType, exceptionType)
                   .AddParameter(TessageTable.FailingTimeMilliseconds, (long)failingTime.TotalMilliseconds)
                   .ExecuteNonQueryAsync().caf()).caf();
   }

   public async Task<int> MarkAsFailedAsync(TessageId tessageId, TypeId storedType, TypeId? wrappedTeventType, DateTime markedFailedUtc)
   {
      int? wrappedId = wrappedTeventType == null ? null : _typeIdInterner.GetOrInternId(wrappedTeventType);
      _tessageTypes.Include(_typeIdInterner.GetOrInternId(storedType), wrappedId);
      return await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.InboxTessages}
                            SET {TessageTable.Status} = {(int)InboxTessageStatus.Failed},
                                {TessageTable.FailedWrappedTeventTypeId} = @{TessageTable.FailedWrappedTeventTypeId},
                                {TessageTable.MarkedFailedUtc} = @{TessageTable.MarkedFailedUtc}
                        WHERE {TessageTable.TessageId} = @{TessageTable.TessageId}
                            AND {TessageTable.Status} = {(int)InboxTessageStatus.UnHandled}
                        """)
                   .AddNullableParameter(TessageTable.FailedWrappedTeventTypeId, Microsoft.Data.Sqlite.SqliteType.Integer, wrappedId)
                   .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString())
                   .AddDateTime2Parameter(TessageTable.MarkedFailedUtc, markedFailedUtc)
                   .ExecuteNonQueryAsync().caf()).caf();
   }

   public async Task<(int FailedTries, DateTime? MarkedFailedUtc)> ReadFailureStateAsync(TessageId tessageId) =>
      await _connectionFactory.UseCommandAsync(async command =>
      {
         //SQLite takes the write lock with a no-op update so this read waits for the previous writer to commit or roll back.
         command.SetCommandText(
                   $"""
                    UPDATE {_tables.InboxTessages} SET {TessageTable.Status} = {TessageTable.Status} WHERE {TessageTable.TessageId} = @{TessageTable.TessageId};
                    SELECT {TessageTable.ExceptionCount}, {TessageTable.MarkedFailedUtc}
                    FROM {_tables.InboxTessages}
                    WHERE {TessageTable.TessageId} = @{TessageTable.TessageId}
                    """)
                .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString());
         var reader = await command.ExecuteReaderAsync().caf();
         await using var _ = reader.caf();
         Contract.State.Assert(await reader.ReadAsync().caf());
         return (reader.GetInt32(0), await reader.IsDBNullAsync(1).caf() ? (DateTime?)null : new DateTime(reader.GetInt64(1), DateTimeKind.Utc));
      }).caf();

   public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query)
   {
      // The TypeId column holds an interned int. Resolve it to the canonical type string AFTER the reader has
      // closed — resolving during the read could open a second connection on a cache miss while the reader is held.
      if(query.TessageType != null && !_tessageTypes.Loaded) await InitAsync().caf();
      var typeCondition = _tessageTypes.SqlCondition(query.TessageType, _typeIdInterner.GetTypeId);
      var raw = await _connectionFactory.UseCommandAsync(
         async command =>
         {
            var rows = new List<(long GeneratedId, TessageId TessageId, EndpointId SenderEndpointId, int TypeId, string Body, int ExceptionCount, long FailingTimeMilliseconds, DateTime MarkedFailedUtc, string ExceptionType, string ExceptionMessage, string ExceptionStackTrace, int? WrappedTypeId)>();

            command.SetCommandText(
                      $"""

                       SELECT {TessageTable.GeneratedId}, {TessageTable.TessageId}, {TessageTable.SenderEndpointId}, {TessageTable.TypeId}, {TessageTable.Body},
                              {TessageTable.ExceptionCount}, {TessageTable.FailingTimeMilliseconds}, {TessageTable.MarkedFailedUtc},
                              {TessageTable.ExceptionType}, {TessageTable.ExceptionMessage}, {TessageTable.ExceptionStackTrace}, {TessageTable.FailedWrappedTeventTypeId}
                       FROM {_tables.InboxTessages}
                       WHERE {TessageTable.Status} = {(int)InboxTessageStatus.Failed}
                           {query.SqlCondition}
                           {typeCondition}
                       ORDER BY {TessageTable.MarkedFailedUtc}, {TessageTable.GeneratedId}
                       LIMIT @PageSize

                       """)
                   .AddParameter("PageSize", query.PageSize);
            if(query.Cursor.MarkedFromUtc is {} markedFromUtc)
               command.AddDateTime2Parameter("MarkedFromUtc", markedFromUtc)
                      .AddParameter("AfterGeneratedId", query.Cursor.AfterGeneratedId);
            if(query.Id is {} id) command.AddMediumTextParameter(TessageTable.TessageId, id.ToString());

            var reader = await command.ExecuteReaderAsync().caf();
            await using var _ = reader.caf();
            while(await reader.ReadAsync().caf())
            {
               rows.Add((reader.GetInt64(0),
                         new TessageId(reader.GetGuidFromString(1)),
                         new EndpointId(reader.GetGuidFromString(2)),
                         reader.GetInt32(3),
                         reader.GetString(4),
                         reader.GetInt32(5),
                         reader.GetInt64(6),
                         new DateTime(reader.GetInt64(7), DateTimeKind.Utc),
                         reader.GetString(8),
                         reader.GetString(9),
                         reader.GetString(10),
                         await reader.IsDBNullAsync(11).caf() ? null : reader.GetInt32(11)));
            }

            return rows;
         }).caf();

      return [..raw.Select(row => new ITessagingSqlLayer.FailedTessage(
                              generatedId: row.GeneratedId,
                              tessageId: row.TessageId,
                              senderEndpointId: row.SenderEndpointId,
                              typeId: _typeIdInterner.GetTypeId(row.TypeId),
                              wrappedTeventType: row.WrappedTypeId is {} wrappedId ? _typeIdInterner.GetTypeId(wrappedId).Type : null,
                              serializedTessage: row.Body,
                              failedTries: row.ExceptionCount,
                              failingTime: TimeSpan.FromMilliseconds(row.FailingTimeMilliseconds),
                              markedFailedUtc: row.MarkedFailedUtc,
                              exceptionType: row.ExceptionType,
                              exceptionMessage: row.ExceptionMessage,
                              exceptionStackTrace: row.ExceptionStackTrace))];
   }

   public async Task<ITessagingSqlLayer.UnHandledTessage?> TryMarkForRetryAsync(TessageId tessageId)
   {
      if(!await TryMarkTheRowForRetryAsync(tessageId).caf()) return null;

      //Read after the update, outside it: the row's sender, type and body never change, and its count of failed tries changes
      //only with a try, which waits for this retry to enqueue the tessage.
      var (senderEndpointId, typeId, body, exceptionCount) = await _connectionFactory.UseCommandAsync(
         async command =>
         {
            command.SetCommandText(
                      $"""

                       SELECT {TessageTable.SenderEndpointId}, {TessageTable.TypeId}, {TessageTable.Body}, {TessageTable.ExceptionCount}
                       FROM {_tables.InboxTessages}
                       WHERE {TessageTable.TessageId} = @{TessageTable.TessageId}

                       """)
                   .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString());

            var reader = await command.ExecuteReaderAsync().caf();
            await using var _ = reader.caf();
            Contract.State.Assert(await reader.ReadAsync().caf(), () => $"The inbox has no row for tessage {tessageId}, which it has just marked for retry.");
            return (new EndpointId(reader.GetGuidFromString(0)), reader.GetInt32(1), reader.GetString(2), reader.GetInt32(3));
         }).caf();

      // The TypeId column holds an interned int, resolved once the reader has closed: resolving could open a second
      // connection on a cache miss.
      return new ITessagingSqlLayer.UnHandledTessage(tessageId, senderEndpointId, _typeIdInterner.GetTypeId(typeId), body, failedTries: exceptionCount, failingTime: TimeSpan.Zero);
   }

   async Task<bool> TryMarkTheRowForRetryAsync(TessageId tessageId) =>
      1 == await _connectionFactory.UseCommandAsync(
         async command => await command
                   .SetCommandText(
                       $"""

                        UPDATE {_tables.InboxTessages}
                            SET {TessageTable.Status} = {(int)InboxTessageStatus.UnHandled},
                                {TessageTable.FailedWrappedTeventTypeId} = NULL,
                                {TessageTable.MarkedFailedUtc} = NULL,
                                {TessageTable.FailingTimeMilliseconds} = 0
                        WHERE {TessageTable.TessageId} = @{TessageTable.TessageId}
                            AND {TessageTable.Status} = {(int)InboxTessageStatus.Failed}
                        """)
                   .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString())
                   .ExecuteNonQueryAsync().caf()).caf();

   public async Task InitAsync()
   {
      _schemaManager.EnsureSchemaInitialized();
      await _connectionFactory.UseCommandAsync(command => _tessageTypes.ReadExistingAsync(command, _tables)).caf();
   }
}
