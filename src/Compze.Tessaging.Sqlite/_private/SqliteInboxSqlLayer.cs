using Microsoft.Data.Sqlite;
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
   readonly InboxTessageTypes _tessageTypes = new(typeIdInterner.GetTypeId, typeIdInterner.TryGetTypeId);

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

   public void SaveTessageSentToItself(TessageId tessageId, TypeId typeId, string serializedTessage, EndpointId endpointId)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      var internedTypeId = _typeIdInterner.GetOrInternId(typeId);
      //The advance and the tessage's row commit together. The advance's row lock is held to the end of the sender's
      //transaction, so the sends to the endpoint itself commit one after another, in the order of their sequence numbers.
      TransactionScopeCe.Execute(() =>
      {
         AssertTheStreamToItselfAdvanced(_connectionFactory.UseCommand(command => TheAdvanceOfTheStreamToItself(command, endpointId).ExecuteNonQuery()));
         InsertTheTessagesRow(tessageId, internedTypeId, endpointId, GetLastAdmittedSequenceNumber(endpointId), serializedTessage);
      });
   }

   public async Task SaveTessageSentToItselfAsync(TessageId tessageId, TypeId typeId, string serializedTessage, EndpointId endpointId, CancellationToken cancellationToken)
   {
      // Intern before opening a connection: interning may hit the database, and nesting a second connection
      // inside a held one deadlocks the pool.
      var internedTypeId = _typeIdInterner.GetOrInternId(typeId);
      //The advance and the tessage's row commit together. The advance's row lock is held to the end of the sender's
      //transaction, so the sends to the endpoint itself commit one after another, in the order of their sequence numbers.
      await TransactionScopeCe.ExecuteAsync(async () =>
      {
         AssertTheStreamToItselfAdvanced(await _connectionFactory.UseCommandAsync(async command => await TheAdvanceOfTheStreamToItself(command, endpointId).ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf());
         var sequenceNumber = await GetLastAdmittedSequenceNumberAsync(endpointId, cancellationToken).caf();
         await InsertTheTessagesRowAsync(tessageId, internedTypeId, endpointId, sequenceNumber, serializedTessage, cancellationToken).caf();
         cancellationToken.ThrowIfCancellationRequested();
      }).caf();
   }

   ///<summary>The update that advances the endpoint's stream to itself by one, taking its admission row's lock to the end of the<br/>
   /// sender's transaction.</summary>
   SqliteCommand TheAdvanceOfTheStreamToItself(SqliteCommand command, EndpointId endpointId) =>
      command.SetCommandText(
                 $"""

                  UPDATE {_tables.InboxDeliveryStreamAdmissions}
                      SET {Admissions.LastAdmittedSequenceNumber} = {Admissions.LastAdmittedSequenceNumber} + 1
                  WHERE {Admissions.SenderEndpointId} = @{Admissions.SenderEndpointId}

                  """)
             .AddMediumTextParameter(Admissions.SenderEndpointId, endpointId.ToString());

   void AssertTheStreamToItselfAdvanced(int advanced) =>
      Contract.State.Assert(advanced == 1, () => $"The endpoint's stream to itself has no row in {_tables.InboxDeliveryStreamAdmissions}: the inbox opens it at its start, before it admits anything the endpoint sends itself.");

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

   void InsertTheTessagesRow(TessageId tessageId, int internedTypeId, EndpointId senderEndpointId, long sequenceNumber, string serializedTessage) =>
      _connectionFactory.UseCommand(command => TheInsertOfTheTessagesRow(command, tessageId, internedTypeId, senderEndpointId, sequenceNumber, serializedTessage).ExecuteNonQuery());

   async Task InsertTheTessagesRowAsync(TessageId tessageId, int internedTypeId, EndpointId senderEndpointId, long sequenceNumber, string serializedTessage, CancellationToken cancellationToken = default) =>
      await _connectionFactory.UseCommandAsync(async command => await TheInsertOfTheTessagesRow(command, tessageId, internedTypeId, senderEndpointId, sequenceNumber, serializedTessage).ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();

   SqliteCommand TheInsertOfTheTessagesRow(SqliteCommand command, TessageId tessageId, int internedTypeId, EndpointId senderEndpointId, long sequenceNumber, string serializedTessage) =>
      command.SetCommandText(
                 $"""

                  INSERT INTO {_tables.InboxTessages}
                              ({TessageTable.TessageId},  {TessageTable.TypeId},  {TessageTable.SenderEndpointId},  {TessageTable.DeliveryStreamSequenceNumber},  {TessageTable.Body}, {TessageTable.Status})
                      VALUES (@{TessageTable.TessageId}, @{TessageTable.TypeId}, @{TessageTable.SenderEndpointId}, @{TessageTable.DeliveryStreamSequenceNumber}, @{TessageTable.Body}, {(int)InboxTessageStatus.UnHandled})

                  """)
             .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString())
             .AddParameter(TessageTable.TypeId, internedTypeId)
             .AddMediumTextParameter(TessageTable.SenderEndpointId, senderEndpointId.ToString())
             .AddParameter(TessageTable.DeliveryStreamSequenceNumber, sequenceNumber)
             .AddMediumTextParameter(TessageTable.Body, serializedTessage);

   long GetLastAdmittedSequenceNumber(EndpointId senderEndpointId) =>
      _connectionFactory.UseCommand(command => (long)TheReadOfTheLastAdmittedSequenceNumber(command, senderEndpointId).ExecuteScalar()!);

   async Task<long> GetLastAdmittedSequenceNumberAsync(EndpointId senderEndpointId, CancellationToken cancellationToken = default) =>
      await _connectionFactory.UseCommandAsync(async command => (long)(await TheReadOfTheLastAdmittedSequenceNumber(command, senderEndpointId).ExecuteScalarAsync(cancellationToken).caf())!, cancellationToken).caf();

   SqliteCommand TheReadOfTheLastAdmittedSequenceNumber(SqliteCommand command, EndpointId senderEndpointId) =>
      command.SetCommandText(
                 $"""

                  SELECT COALESCE(MAX({Admissions.LastAdmittedSequenceNumber}), 0)
                  FROM {_tables.InboxDeliveryStreamAdmissions}
                  WHERE {Admissions.SenderEndpointId} = @{Admissions.SenderEndpointId}

                  """)
             .AddMediumTextParameter(Admissions.SenderEndpointId, senderEndpointId.ToString());

   //SQLite has no row locks: the claim is a same-value write, whose enlistment takes the per-database write lock the
   //caller's ambient handling transaction then holds to its end - a racing claimant waits there and finds the status
   //changed. changes() counts matched rows even when the written value is unchanged, so 1 row means claimed.
   public async Task<bool> TryClaimForHandlingAsync(TessageId tessageId, CancellationToken cancellationToken) =>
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
                   .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();

   public async Task<IReadOnlyList<ITessagingSqlLayer.UnHandledTessage>> GetUnHandledTessagesAsync(CancellationToken cancellationToken)
   {
      // The TypeId column holds an interned int. Resolve it to the canonical type string AFTER the reader has
      // closed — resolving during the read could open a second connection on a cache miss while the reader is held.
      var raw = await TransactionScopeCe.ExecuteAsync(() => _connectionFactory.UseCommandAsync(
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

            var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
            await using var _ = reader.caf();
            while(await reader.ReadAsync(cancellationToken).caf())
            {
               rows.Add((new TessageId(reader.GetGuidFromString(0)),
                         new EndpointId(reader.GetGuidFromString(1)),
                         reader.GetInt32(2),
                         reader.GetString(3),
                         reader.GetInt32(4),
                         reader.GetInt64(5)));
            }

            return rows;
         }, cancellationToken)).caf();

      return [..raw.Select(row => new ITessagingSqlLayer.UnHandledTessage(
                              tessageId: row.TessageId,
                              senderEndpointId: row.SenderEndpointId,
                              typeId: _typeIdInterner.GetTypeId(row.TypeId),
                              serializedTessage: row.Body,
                              failedTries: row.ExceptionCount,
                              failingTime: TimeSpan.FromMilliseconds(row.FailingTimeMilliseconds)))];
   }

   public async Task<int> MarkAsSucceededAsync(TessageId tessageId, CancellationToken cancellationToken)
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
              .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }

   public async Task<int> RecordFailedTryAsync(TessageId tessageId, string exceptionStackTrace, string exceptionMessage, string exceptionType, TimeSpan failingTime, CancellationToken cancellationToken)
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
                   .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }

   public async Task<int> MarkAsFailedAsync(TessageId tessageId, TypeId storedType, TypeId? wrappedTeventType, DateTime markedFailedUtc, CancellationToken cancellationToken)
   {
      int? wrappedId = wrappedTeventType == null ? null : _typeIdInterner.GetOrInternId(wrappedTeventType);
      _tessageTypes.Include(_typeIdInterner.GetOrInternId(storedType), storedType.Type, wrappedId, wrappedTeventType?.Type);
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
                   .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
   }

   public async Task<IReadOnlyList<ITessagingSqlLayer.FailedTessage>> GetFailedTessagesAsync(FailedTessagesQuery query, CancellationToken cancellationToken)
   {
      var typeCondition = _tessageTypes.SqlCondition(query.TessageType);
      return await _connectionFactory.UseReadOnlyCommandAsync(
         async command =>
         {
            var rows = new List<ITessagingSqlLayer.FailedTessage>();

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

            var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
            await using var _ = reader.caf();
            while(await reader.ReadAsync(cancellationToken).caf())
            {
               rows.Add(new(generatedId: reader.GetInt64(0),
                            tessageId: new TessageId(reader.GetGuidFromString(1)),
                            senderEndpointId: new EndpointId(reader.GetGuidFromString(2)),
                            types: _tessageTypes,
                            storedTypeId: reader.GetInt32(3),
                            wrappedTypeId: await reader.IsDBNullAsync(11, cancellationToken).caf() ? null : reader.GetInt32(11),
                            serializedTessage: reader.GetString(4),
                            failedTries: reader.GetInt32(5),
                            failingTime: TimeSpan.FromMilliseconds(reader.GetInt64(6)),
                            markedFailedUtc: new DateTime(reader.GetInt64(7), DateTimeKind.Utc),
                            exceptionType: reader.GetString(8),
                            exceptionMessage: reader.GetString(9),
                            exceptionStackTrace: reader.GetString(10)));
            }

            return rows;
         }, cancellationToken).caf();
   }

   public async Task<ITessagingSqlLayer.UnHandledTessage?> TryMarkForRetryAsync(TessageId tessageId, CancellationToken cancellationToken)
   {
      if(!await TryMarkTheRowForRetryAsync(tessageId, cancellationToken).caf()) return null;

      //Read the row within the retry's transaction, so cancellation before the read completes also withdraws the update.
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

            var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
            await using var _ = reader.caf();
            Contract.State.Assert(await reader.ReadAsync(cancellationToken).caf(), () => $"The inbox has no row for tessage {tessageId}, which it has just marked for retry.");
            return (new EndpointId(reader.GetGuidFromString(0)), reader.GetInt32(1), reader.GetString(2), reader.GetInt32(3));
         }, cancellationToken).caf();

      // The TypeId column holds an interned int, resolved once the reader has closed: resolving could open a second
      // connection on a cache miss.
      return new ITessagingSqlLayer.UnHandledTessage(tessageId, senderEndpointId, _typeIdInterner.GetTypeId(typeId), body, failedTries: exceptionCount, failingTime: TimeSpan.Zero);
   }

   async Task<bool> TryMarkTheRowForRetryAsync(TessageId tessageId, CancellationToken cancellationToken) =>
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
                            AND NOT EXISTS (SELECT 1 FROM {_tables.TommandAttempts} WHERE TommandId = @{TessageTable.TessageId})
                        """)
                   .AddMediumTextParameter(TessageTable.TessageId, tessageId.ToString())
                   .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();

   public async Task InitAsync(bool includeUnhandledTypes = true)
   {
      _schemaManager.EnsureSchemaInitialized();
      var ids = await _connectionFactory.UseCommandAsync(command => InboxTessageTypes.ReadInternedIdsAsync(command, _tables, includeUnhandledTypes)).caf();
      _tessageTypes.IncludeExisting(ids);
   }
}
