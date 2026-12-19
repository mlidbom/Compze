using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.MicrosoftSql.Commands;
using Compze.Sql.MicrosoftSql.Connections;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Data.SqlClient;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

public class When_executing_a_cancellable_SQL_Server_scalar : UniversalTestBase
{
   public When_executing_a_cancellable_SQL_Server_scalar()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification exercises SqlClient.");
   }

   [PCT] public async Task cancellation_at_execution_start_interrupts_the_batch()
   {
      using var cancellation = new CancellationTokenSource();
      (await InvokingAsync(Run).Must().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Must().Be(cancellation.Token);

      async Task Run() => await WithCommand(command =>
      {
         command.CommandTimeout = 5;
         command.CommandText = "WAITFOR DELAY '00:00:15'; SELECT 42";
         return CancelSqlClientCommandAtBeginExecute.During(cancellation, command.ExecuteCancellableScalarAsync);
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

   static async Task<TResult> WithCommand<TResult>(Func<SqlCommand, Task<TResult>> execute, CancellationToken token)
   {
      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_executing_a_cancellable_SQL_Server_scalar));
      return await database.Container.Resolve<IMsSqlConnectionPool>().UseCommandAsync(execute, token);
   }
}
