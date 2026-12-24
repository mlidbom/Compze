using Compze.Internals.Contracts;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MySql.Commands;
using Compze.Threading.Tasks;
using MySqlConnector;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;
using Runner = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.TommandRunnerOwnershipSchemaStrings;
using Compze.Tessaging._private.SqlLayer;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging.MySql._private;

partial class MySqlInboxSqlLayer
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
                      .AddNullableParameter(Runner.LockDomainId, MySqlDbType.Guid, ownership.LockDomainId)
                      .AddNullableParameter(Runner.Generation, MySqlDbType.Guid, ownership.Generation)
                      .AddNullableParameter(Runner.Location, MySqlDbType.Text, ownership.Location)
                      .AddNullableParameter(Runner.MachineId, MySqlDbType.Text, ownership.MachineId)
                      .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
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
                .AddParameter(TessageTable.AttemptPhase, MySqlDbType.Int16, (short)attempt.Phase)
                .AddParameter(TessageTable.ExceptionCount, attempt.FailedHandlingAttempts)
                .AddParameter(TessageTable.FailingDurationMilliseconds, (long)attempt.FailingDuration.TotalMilliseconds)
                .AddNullableParameter(TessageTable.RetryDueUtc, MySqlDbType.DateTime, attempt.RetryDueUtc)
                .AddNullableParameter(TessageTable.LastFailureUtc, MySqlDbType.DateTime, attempt.LastFailureUtc)
                .AddParameter(TessageTable.LastFailureWasTimeout, MySqlDbType.Bit, attempt.LastFailureWasTimeout)
                .AddNullableParameter(TessageTable.ExceptionMessage, MySqlDbType.MediumText, attempt.Message)
                .AddNullableParameter(TessageTable.ExceptionStackTrace, MySqlDbType.MediumText, attempt.StackTrace);
         command.Parameters.Add(new MySqlParameter(TessageTable.ExceptionType, MySqlDbType.VarString, 500) {Value = (object?)attempt.ExceptionType ?? DBNull.Value});
         return await command.ExecuteNonQueryAsync(cancellationToken).caf();
      }, cancellationToken).caf();
      Contract.State.Assert(written == 1);
   }
}
