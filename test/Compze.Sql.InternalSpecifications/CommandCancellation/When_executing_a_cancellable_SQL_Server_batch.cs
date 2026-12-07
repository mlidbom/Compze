using System.Data;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Data.SqlClient;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

public class When_executing_a_cancellable_SQL_Server_batch : UniversalTestBase
{
   public When_executing_a_cancellable_SQL_Server_batch()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification exercises SqlClient.");
   }

   [PCT] public Task a_scalar_can_be_cancelled_at_execution_start() =>
      AssertCancellationAtExecutionStart((command, token) => command.ExecuteCancellableScalarAsync(token));

   [PCT] public Task a_non_query_can_be_cancelled_at_execution_start() =>
      AssertCancellationAtExecutionStart((command, token) => command.ExecuteCancellableNonQueryAsync(token));

   [PCT] public Task a_reader_can_be_cancelled_at_execution_start() =>
      AssertCancellationAtExecutionStart((command, token) => command.UseCancellableReaderAsync(reader => reader.ReadAsync(token), token));

   static async Task AssertCancellationAtExecutionStart<TResult>(Func<SqlCommand, CancellationToken, Task<TResult>> execute)
   {
      using var cancellation = new CancellationTokenSource();
      (await InvokingAsync(Run).Must().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Must().Be(cancellation.Token);

      async Task Run() => await WithCommand(command =>
      {
         command.CommandTimeout = 5;
         command.CommandText = "WAITFOR DELAY '00:00:15'; SELECT 42";
         return CancelSqlClientCommandAtBeginExecute.During(cancellation, token => execute(command, token));
      }, cancellation.Token);
   }

   [PCT] public async Task scalar_distinguishes_no_rows_from_SQL_NULL_and_the_command_can_be_reused()
   {
      using var cancellation = new CancellationTokenSource();
      var value = await WithCommand(async command =>
      {
         const string emptyResult = "SELECT 42 WHERE 1 = 0";
         command.CommandText = emptyResult;
         Assert.Null(await command.ExecuteCancellableScalarAsync(cancellation.Token));
         command.CommandText.Must().Be(emptyResult);
         command.CommandText = "SELECT CAST(NULL AS int)";
         Assert.Same(DBNull.Value, await command.ExecuteCancellableScalarAsync(cancellation.Token));
         command.CommandText = "SELECT 42 UNION ALL SELECT 99";
         return await command.ExecuteCancellableScalarAsync(cancellation.Token);
      }, cancellation.Token);
      Assert.Equal(42, value);
   }

   [PCT] public async Task non_query_counts_all_affected_rows_and_populates_output_parameters()
   {
      using var cancellation = new CancellationTokenSource();
      var affectedRows = await WithCommand(async command =>
      {
         command.CommandText = "SELECT 42";
         (await command.ExecuteCancellableNonQueryAsync(cancellation.Token)).Must().Be(-1);
         command.CommandText = "DECLARE @rows TABLE (Value int); INSERT @rows VALUES (1), (2); SELECT Value FROM @rows; UPDATE @rows SET Value = 3; SET @output = 42;";
         var output = command.Parameters.Add("@output", SqlDbType.Int);
         output.Direction = ParameterDirection.Output;
         var count = await command.ExecuteCancellableNonQueryAsync(cancellation.Token);
         Assert.Equal(42, output.Value);
         return count;
      }, cancellation.Token);
      affectedRows.Must().Be(4);
   }

   [PCT] public async Task the_reader_starts_at_the_first_original_result_and_preserves_later_results()
   {
      using var cancellation = new CancellationTokenSource();
      var lastValue = await WithCommand(command =>
      {
         command.CommandText = "SELECT 42 WHERE 1 = 0; SELECT 99";
         return command.UseCancellableReaderAsync(async reader =>
         {
            (await reader.ReadAsync(cancellation.Token)).Must().BeFalse();
            (await reader.NextResultAsync(cancellation.Token)).Must().BeTrue();
            (await reader.ReadAsync(cancellation.Token)).Must().BeTrue();
            return reader.GetInt32(0);
         }, cancellation.Token);
      }, cancellation.Token);
      lastValue.Must().Be(99);
   }

   static async Task<TResult> WithCommand<TResult>(Func<SqlCommand, Task<TResult>> execute, CancellationToken token)
   {
      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_executing_a_cancellable_SQL_Server_batch));
      return await database.Container.Resolve<IMsSqlConnectionPool>().UseCommandAsync(execute, token);
   }
}
