using System.Globalization;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

public class When_SqlClient_begins_executing_a_reader : UniversalTestBase
{
   [PCT] public async Task cancellation_reaches_the_caller_with_its_token_even_when_the_reader_runs_in_another_UI_culture()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_SqlClient_begins_executing_a_reader));
      var pool = database.Container.Resolve<IMsSqlConnectionPool>();
      using var cancellation = new CancellationTokenSource();
      CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
      var reading = pool.UseCommandAsync(command => Task.Run(async () =>
      {
         CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
         command.CommandText = "SELECT 1";
         await using var reader = await CancelSqlClientCommandAtBeginExecute.During(cancellation, command.ExecuteReaderAsync);
         return reader.HasRows;
      }, TestContext.Current.CancellationToken), cancellation.Token);

      (await InvokingAsync(() => reading).Must().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Must().Be(cancellation.Token);
   }

   [PCT] public async Task missing_command_text_still_reaches_a_caller_whose_token_was_cancelled_at_reader_start()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_SqlClient_begins_executing_a_reader));
      var pool = database.Container.Resolve<IMsSqlConnectionPool>();
      using var cancellation = new CancellationTokenSource();
      var reading = pool.UseCommandAsync(async command =>
      {
         await using var reader = await CancelSqlClientCommandAtBeginExecute.During(cancellation, command.ExecuteReaderAsync);
         return reader.HasRows;
      }, cancellation.Token);

      await InvokingAsync(() => reading).Must().ThrowAsync<InvalidOperationException>();
      cancellation.IsCancellationRequested.Must().BeTrue();
   }
}
