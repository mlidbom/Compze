using Compze.Contracts;
using Compze.Internals.Sql.Common.Commands;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Compze.Threading.Tasks;
using System.Data;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageBus._internal.AtLeastOnce;
using Runner = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.TommandRunnerOwnershipSchemaStrings;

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

   public async Task ForgetSucceededAttemptAsync(TessageId id, CancellationToken cancellationToken)
   {
      var removed = await _connectionFactory.UseCommandAsync(async command =>
         await command.SetCommandText($"DELETE FROM {_tables.TommandAttempts} WHERE TommandId = @TommandId")
                      .AddParameter("TommandId", id.Value)
                      .ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      Contract.State.Assert(removed == 1);
   }

   public async Task<string?> ReadAttemptAsync(TessageId id, CancellationToken cancellationToken) =>
      await _connectionFactory.UseCommandAsync(async command =>
         (string?)await command.SetCommandText($"SELECT StateData FROM {_tables.TommandAttempts} WHERE TommandId = @TommandId")
                               .AddParameter("TommandId", id.Value)
                               .ExecuteScalarAsync(cancellationToken).caf(), cancellationToken).caf();

   public async Task WriteAttemptAsync(TessageId id, string state, bool creating, CancellationToken cancellationToken)
   {
      var sql = creating ? $"INSERT INTO {_tables.TommandAttempts} (TommandId, StateData) VALUES (@TommandId, @StateData)"
                         : $"UPDATE {_tables.TommandAttempts} SET StateData = @StateData WHERE TommandId = @TommandId";
      var written = await _connectionFactory.UseCommandAsync(async command =>
         await command.SetCommandText(sql).AddParameter("TommandId", id.Value)
                      .AddNVarcharMaxParameter("StateData", state).ExecuteNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      Contract.State.Assert(written == 1);
   }
}
