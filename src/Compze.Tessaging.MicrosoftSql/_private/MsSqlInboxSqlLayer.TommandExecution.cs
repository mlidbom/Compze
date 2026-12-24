using Compze.Internals.Contracts;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Threading.Tasks;
using System.Data;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;
using Runner = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.TommandRunnerOwnershipSchemaStrings;
using Microsoft.Data.SqlClient;
using Compze.Tessaging._private.SqlLayer;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;

namespace Compze.Tessaging.MicrosoftSql._private;

partial class MsSqlInboxSqlLayer
{
   public async Task<TommandRunnerOwnershipState?> LockAndReadRunnerOwnershipAsync(bool forUpdate, CancellationToken cancellationToken)
   {
      var hint = forUpdate ? "WITH (UPDLOCK, HOLDLOCK)" : "WITH (HOLDLOCK)";
      var rows = await _connectionFactory.ReadRowsAsync(
         command => command.SetCommandText($"SELECT {StoredTommandExecution.RunnerOwnershipColumns} FROM {_tables.TommandRunnerOwnership} {hint} WHERE {Runner.Slot} = 1"),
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
                      .AddNullableParameter(Runner.LockDomainId, SqlDbType.UniqueIdentifier, ownership.LockDomainId)
                      .AddNullableParameter(Runner.Generation, SqlDbType.UniqueIdentifier, ownership.Generation)
                      .AddNullableParameter(Runner.Location, SqlDbType.NVarChar, ownership.Location)
                      .AddNullableParameter(Runner.MachineId, SqlDbType.NVarChar, ownership.MachineId)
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
                .AddParameter(TessageTable.AttemptPhase, SqlDbType.SmallInt, (short)attempt.Phase)
                .AddParameter(TessageTable.ExceptionCount, attempt.FailedHandlingAttempts)
                .AddParameter(TessageTable.FailingDurationMilliseconds, (long)attempt.FailingDuration.TotalMilliseconds)
                .AddNullableParameter(TessageTable.RetryDueUtc, SqlDbType.DateTime2, attempt.RetryDueUtc)
                .AddNullableParameter(TessageTable.LastFailureUtc, SqlDbType.DateTime2, attempt.LastFailureUtc)
                .AddParameter(TessageTable.LastFailureWasTimeout, SqlDbType.Bit, attempt.LastFailureWasTimeout)
                .AddNullableParameter(TessageTable.ExceptionMessage, SqlDbType.NVarChar, attempt.Message)
                .AddNullableParameter(TessageTable.ExceptionStackTrace, SqlDbType.NVarChar, attempt.StackTrace);
         command.Parameters.Add(new SqlParameter(TessageTable.ExceptionType, SqlDbType.NVarChar, 500) {Value = (object?)attempt.ExceptionType ?? DBNull.Value});
         return await command.ExecuteNonQueryAsync(cancellationToken).caf();
      }, cancellationToken).caf();
      Contract.State.Assert(written == 1);
   }
}
