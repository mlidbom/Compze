using Compze.Internals.Contracts;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.PostgreSql.Commands;
using Compze.Threading.Tasks;
using NpgsqlTypes;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;
using Runner = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.TommandRunnerOwnershipSchemaStrings;
using Npgsql;
using Compze.SystemBX;
using Compze.Tessaging._private.SqlLayer;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging.PostgreSql._private;

partial class PgSqlInboxSqlLayer
{
   public async Task<TommandRunnerOwnershipState?> LockAndReadRunnerOwnershipAsync(bool forUpdate, CancellationToken cancellationToken)
   {
      var lockingClause = forUpdate ? "FOR UPDATE" : "FOR SHARE";
      var rows = await _connectionFactory.ReadRowsAsync(
         command => command.SetCommandText($"SELECT {StoredTommandExecution.RunnerOwnershipColumns} FROM {_tables.TommandRunnerOwnership} WHERE {Runner.Slot} = 1 {lockingClause}"),
         StoredTommandExecution.ReadRunnerOwnership, cancellationToken).caf();
      return rows.SingleOrDefault();
   }

   ///<summary>Creates the one row, or updates the row of the same <see cref="TommandRunnerOwnershipState.StoreId"/>, which never changes.</summary>
   public async Task WriteRunnerOwnershipAsync(TommandRunnerOwnershipState ownership, bool creating, CancellationToken cancellationToken)
   {
      var sql = creating ? $"INSERT INTO {_tables.TommandRunnerOwnership} ({Runner.Slot}, {Runner.StoreId}, {Runner.LockDomainId}, {Runner.Generation}, {Runner.Location}, {Runner.MachineId}) VALUES (1, @{Runner.StoreId}, @{Runner.LockDomainId}, @{Runner.Generation}, @{Runner.Location}, @{Runner.MachineId})"
                         : $"UPDATE {_tables.TommandRunnerOwnership} SET {Runner.LockDomainId} = @{Runner.LockDomainId}, {Runner.Generation} = @{Runner.Generation}, {Runner.Location} = @{Runner.Location}, {Runner.MachineId} = @{Runner.MachineId} WHERE {Runner.Slot} = 1 AND {Runner.StoreId} = @{Runner.StoreId}";
      var written = await _connectionFactory.UseCommandAsync(async command =>
         await command.SetCommandText(sql)
                      .AddParameter(Runner.StoreId, ownership.StoreId)
                      .AddNullableParameter(Runner.LockDomainId, NpgsqlDbType.Uuid, ownership.LockDomainId)
                      .AddNullableParameter(Runner.Generation, NpgsqlDbType.Uuid, ownership.Generation)
                      .AddNullableParameter(Runner.Location, NpgsqlDbType.Text, ownership.Location)
                      .AddNullableParameter(Runner.MachineId, NpgsqlDbType.Text, ownership.MachineId)
                      .ExecutePreparedNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      Contract.State.Assert(written == 1);
   }

   public async Task<AttemptState?> ReadAttemptAsync(TessageId id, CancellationToken cancellationToken)
   {
      var rows = await _connectionFactory.ReadRowsAsync(
         command => command.SetCommandText($"SELECT {StoredTommandExecution.AttemptColumns} FROM {_tables.InboxTessages} WHERE {TessageTable.TessageId} = @{TessageTable.TessageId}")
                           .AddParameter(TessageTable.TessageId, id.Value),
         StoredTommandExecution.ReadAttempt, cancellationToken).caf();
      return rows.SingleOrDefault();
   }

   public async Task WriteAttemptAsync(TessageId id, AttemptState attempt, CancellationToken cancellationToken)
   {
      var written = await _connectionFactory.UseCommandAsync(async command =>
      {
         command.SetCommandText($"""
                                 UPDATE {_tables.InboxTessages}
                                 SET {StoredTommandExecution.AttemptAssignments}
                                 WHERE {TessageTable.TessageId} = @{TessageTable.TessageId} AND {TessageTable.Status} = {(int)InboxTessageStatus.UnHandled}
                                 """)
                .AddParameter(TessageTable.TessageId, id.Value)
                .AddParameter(TessageTable.AttemptNumber, attempt.Number)
                .AddParameter(TessageTable.AttemptGeneration, attempt.Generation)
                .AddParameter(TessageTable.AttemptPhase, NpgsqlDbType.Smallint, (short)attempt.Phase)
                .AddParameter(TessageTable.ExceptionCount, attempt.FailedHandlingAttempts)
                .AddParameter(TessageTable.FailingDurationMilliseconds, (long)attempt.FailingDuration.TotalMilliseconds)
                .AddNullableParameter(TessageTable.RetryDueUtc, NpgsqlDbType.TimestampTz, attempt.RetryDueUtc?.ToUniversalTimeRequiringKind())
                .AddNullableParameter(TessageTable.LastFailureUtc, NpgsqlDbType.TimestampTz, attempt.LastFailureUtc?.ToUniversalTimeRequiringKind())
                .AddParameter(TessageTable.LastFailureWasTimeout, NpgsqlDbType.Boolean, attempt.LastFailureWasTimeout)
                .AddNullableParameter(TessageTable.ExceptionMessage, NpgsqlDbType.Text, attempt.Message)
                .AddNullableParameter(TessageTable.ExceptionStackTrace, NpgsqlDbType.Text, attempt.StackTrace);
         command.Parameters.Add(new NpgsqlParameter(TessageTable.ExceptionType, NpgsqlDbType.Varchar, 500) {Value = (object?)attempt.ExceptionType ?? DBNull.Value});
         return await command.ExecutePreparedNonQueryAsync(cancellationToken).caf();
      }, cancellationToken).caf();
      Contract.State.Assert(written == 1);
   }
}
