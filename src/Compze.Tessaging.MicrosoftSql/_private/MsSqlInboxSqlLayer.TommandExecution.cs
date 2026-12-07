using Microsoft.Data.SqlClient;
using Compze.Tessaging.Endpoints;
using Compze.Contracts;
using Compze.Sql.Common._internal;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Threading.Tasks;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.Transport;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using TessageTable = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxTessageDatabaseSchemaStrings;
using Admissions = Compze.Tessaging._internal.SqlLayer.ITessagingSqlLayer.InboxDeliveryStreamAdmissionsSchemaStrings;
using Compze.Tessaging._private.SqlLayer;

namespace Compze.Tessaging.MicrosoftSql._private;

partial class MsSqlInboxSqlLayer
{
   public async Task<string?> LockAndReadRunnerAsync(CancellationToken cancellationToken) =>
      await _connectionFactory.UseCommandAsync(async command =>
         (string?)await command.SetCommandText($"SELECT StateData FROM {_tables.TommandRunner} WITH (UPDLOCK, HOLDLOCK) WHERE RunnerKey = 1")
                               .ExecuteCancellableScalarAsync(cancellationToken).caf(), cancellationToken).caf();

   public async Task WriteRunnerAsync(string state, bool creating, CancellationToken cancellationToken)
   {
      var sql = creating ? $"INSERT INTO {_tables.TommandRunner} (RunnerKey, StateData) VALUES (1, @StateData)"
                         : $"UPDATE {_tables.TommandRunner} SET StateData = @StateData WHERE RunnerKey = 1";
      var written = await _connectionFactory.UseCommandAsync(async command =>
         await command.SetCommandText(sql).AddNVarcharMaxParameter("StateData", state).ExecuteCancellableNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      Contract.State.Assert(written == 1);
   }

   public async Task ForgetSucceededAttemptAsync(TessageId id, CancellationToken cancellationToken)
   {
      var removed = await _connectionFactory.UseCommandAsync(async command =>
         await command.SetCommandText($"DELETE FROM {_tables.TommandAttempts} WHERE TommandId = @TommandId")
                      .AddParameter("TommandId", id.Value)
                      .ExecuteCancellableNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      Contract.State.Assert(removed == 1);
   }

   public async Task<string?> ReadAttemptAsync(TessageId id, CancellationToken cancellationToken) =>
      await _connectionFactory.UseCommandAsync(async command =>
         (string?)await command.SetCommandText($"SELECT StateData FROM {_tables.TommandAttempts} WHERE TommandId = @TommandId")
                               .AddParameter("TommandId", id.Value)
                               .ExecuteCancellableScalarAsync(cancellationToken).caf(), cancellationToken).caf();

   public async Task WriteAttemptAsync(TessageId id, string state, bool creating, CancellationToken cancellationToken)
   {
      var sql = creating ? $"INSERT INTO {_tables.TommandAttempts} (TommandId, StateData) VALUES (@TommandId, @StateData)"
                         : $"UPDATE {_tables.TommandAttempts} SET StateData = @StateData WHERE TommandId = @TommandId";
      var written = await _connectionFactory.UseCommandAsync(async command =>
         await command.SetCommandText(sql).AddParameter("TommandId", id.Value)
                      .AddNVarcharMaxParameter("StateData", state).ExecuteCancellableNonQueryAsync(cancellationToken).caf(), cancellationToken).caf();
      Contract.State.Assert(written == 1);
   }
}
