using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Common._internal;
using Compze.Sql.Common.Commands;
using Compze.Sql.MySql.Connections;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using MySqlConnector;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

public class When_MySql_interrupts_a_command_while_its_reader_is_consuming_results : UniversalTestBase
{
   protected override Task InitializeAsyncInternal()
   {
      Assert.SkipUnless(TestEnv.SqlLayer == SqlLayer.MySql, "This specification interrupts a MySqlConnector reader.");
      return Task.CompletedTask;
   }

   [PCT] public async Task the_cancellation_exception_carries_the_callers_token()
   {
      using var cancellation = new CancellationTokenSource();
      var interrupted = await InvokingAsync(() => InterruptTheNextResultAsync(cancellation, cancellation.Token)).Must().ThrowAsync<OperationCanceledException>();
      interrupted.Which.CancellationToken.Must().Be(cancellation.Token);
   }

   [PCT] public async Task the_server_error_reaches_a_caller_whose_token_is_still_live()
   {
      using var interruption = new CancellationTokenSource();
      using var caller = new CancellationTokenSource();
      var interrupted = await InvokingAsync(() => InterruptTheNextResultAsync(interruption, caller.Token)).Must().ThrowAsync<MySqlException>();
      interrupted.Which.ErrorCode.Must().Be(MySqlErrorCode.QueryInterrupted);
   }

   static async Task InterruptTheNextResultAsync(CancellationTokenSource interruption, CancellationToken callerToken)
   {
      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_MySql_interrupts_a_command_while_its_reader_is_consuming_results));
      var pool = database.Container.Resolve<IMySqlConnectionPool>();
      const string firstResult = "SELECT 1";
      await using var blocked = await ServerDatabaseCommandBlocker.HoldAsync(database.ReservedDatabase, sql => sql == firstResult, afterMatchedSql: true);
      var reading = pool.UseCommandAsync(async command =>
      {
         command.SetCommandText(firstResult);
         await using var reader = await command.ExecuteReaderAsync(callerToken);
         using var registration = interruption.Token.Register(command.Cancel);
         //MySqlConnector also reads without a cancellation token when it finishes an interrupted command during reader disposal.
         return await reader.NextResultAsync(CancellationToken.None);
      }, callerToken);

      await blocked.AwaitBlockedAsync(TimeSpan.FromSeconds(15));
      await interruption.CancelAsync();
      await reading;
   }

   [PCT] public async Task an_unrelated_server_error_still_reaches_a_caller_whose_token_is_cancelled()
   {
      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_MySql_interrupts_a_command_while_its_reader_is_consuming_results));
      var pool = database.Container.Resolve<IMySqlConnectionPool>();
      using var cancellation = new CancellationTokenSource();
      var reading = pool.UseCommandAsync(async command =>
      {
         await cancellation.CancelAsync();
         command.CommandText = "SELECT MissingColumn";
         return await command.ExecuteScalarAsync(CancellationToken.None);
      }, cancellation.Token);
      var failure = await InvokingAsync(() => reading).Must().ThrowAsync<MySqlException>();
      failure.Which.ErrorCode.Must().Be(MySqlErrorCode.BadFieldError);
   }
}
