using System.Data;
using System.Globalization;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Must;
using Compze.Sql.MicrosoftSql._internal;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Data.SqlClient.Server;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

public class When_SqlClient_is_writing_a_command_that_has_not_been_sent : UniversalTestBase
{
   [PCT] public async Task cancellation_reaches_the_caller_with_the_token_that_interrupted_the_write()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("The first-packet flush is specific to SqlClient.");

      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_SqlClient_is_writing_a_command_that_has_not_been_sent));
      var pool = database.Container.Resolve<IMsSqlConnectionPool>();
      await pool.ExecuteNonQueryAsync("DROP TYPE IF EXISTS dbo.CancellationRows; CREATE TYPE dbo.CancellationRows AS TABLE (Value int)");
      using var cancellation = new CancellationTokenSource();

      try
      {
         var sending = pool.UseCommandAsync(command =>
         {
            command.CommandText = "SELECT Value FROM @rows";
            var rows = command.Parameters.Add("@rows", SqlDbType.Structured);
            rows.TypeName = "dbo.CancellationRows";
            rows.Value = RowsThatCancelBeforeTheFirstPacketIsSent();
            return command.ExecuteNonQueryAsync(cancellation.Token);
         }, cancellation.Token);

         (await InvokingAsync(() => sending).Must().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Must().Be(cancellation.Token);
      }
      finally
      {
         await pool.ExecuteNonQueryAsync("DROP TYPE dbo.CancellationRows");
      }

      IEnumerable<SqlDataRecord> RowsThatCancelBeforeTheFirstPacketIsSent()
      {
         var row = new SqlDataRecord(new SqlMetaData("Value", SqlDbType.Int));
         row.SetInt32(0, 1);
         yield return row;
         cancellation.Cancel();
      }
   }

   [PCT] public async Task an_unrelated_invalid_operation_still_reaches_a_caller_whose_token_is_cancelled()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("The first-packet flush is specific to SqlClient.");

      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_SqlClient_is_writing_a_command_that_has_not_been_sent));
      var pool = database.Container.Resolve<IMsSqlConnectionPool>();
      using var cancellation = new CancellationTokenSource();
      CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
      var unrelated = new InvalidOperationException("Operation cancelled by user.");
      var sending = pool.UseCommandAsync<int>(async _ =>
      {
         await cancellation.CancelAsync();
         throw unrelated;
      }, cancellation.Token);

      var thrown = (await InvokingAsync(() => sending).Must().ThrowAsync<InvalidOperationException>()).Which;
      Assert.Same(unrelated, thrown);
   }
}
