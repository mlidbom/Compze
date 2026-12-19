using System.Data.Common;
using System.Globalization;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Internals.Sql.Common.Connections;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using Xunit;
using Compze.Sql.InternalSpecifications.TestInfrastructure;
using static Compze.Must.MustActions;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

public class When_SqlClient_begins_executing_a_reader
{
   [EachSqlLayerTheory] public async Task cancellation_reaches_the_caller_with_its_token_even_when_the_reader_runs_in_another_UI_culture()
   {
      if(EachSqlLayerTheoryAttribute.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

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

   ///<summary>As <see cref="ICompzeDbConnection{TCommand,TReader}"/> executes every reader: SqlClient's<br/>
   /// <see cref="DbCommand.ExecuteReaderAsync(CancellationToken)"/> rethrows its failure from a continuation of its own.</summary>
   [EachSqlLayerTheory] public async Task cancellation_reaches_the_caller_with_its_token_when_the_reader_is_executed_through_DbCommand()
   {
      if(EachSqlLayerTheoryAttribute.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_SqlClient_begins_executing_a_reader));
      var pool = database.Container.Resolve<IMsSqlConnectionPool>();
      using var cancellation = new CancellationTokenSource();
      var reading = pool.UseCommandAsync(async command =>
      {
         command.CommandText = "SELECT 1";
         DbCommand theDbCommand = command;
         await using var reader = await CancelSqlClientCommandAtBeginExecute.During(cancellation, theDbCommand.ExecuteReaderAsync);
         return reader.HasRows;
      }, cancellation.Token);

      (await InvokingAsync(() => reading).Must().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Must().Be(cancellation.Token);
   }

   ///<summary>Once a process has run SqlClient's continuation often, the JIT can inline it into .NET's continuation task, whose frame then threw<br/>
   /// SqlClient's failure last, as in CI run 50483514655. No specification can make the JIT do that on demand, so this one rethrows<br/>
   /// SqlClient's failure from a continuation of its own, as SqlClient's continuation does.</summary>
   [EachSqlLayerTheory] public async Task cancellation_reaches_the_caller_with_its_token_when_a_frame_outside_SqlClient_threw_it_last()
   {
      if(EachSqlLayerTheoryAttribute.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(When_SqlClient_begins_executing_a_reader));
      var pool = database.Container.Resolve<IMsSqlConnectionPool>();
      using var cancellation = new CancellationTokenSource();
      var reading = pool.UseCommandAsync(async command =>
      {
         command.CommandText = "SELECT 1";
         await using var reader = await RethrownFromAFrameOfItsOwn(CancelSqlClientCommandAtBeginExecute.During(cancellation, command.ExecuteReaderAsync));
         return reader.HasRows;
      }, cancellation.Token);

      (await InvokingAsync(() => reading).Must().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Must().Be(cancellation.Token);

      static Task<TResult> RethrownFromAFrameOfItsOwn<TResult>(Task<TResult> executing) =>
         executing.ContinueWith(static it => it.IsFaulted ? throw it.Exception!.InnerException! : it.GetAwaiter().GetResult(),
                                CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
   }

   [EachSqlLayerTheory] public async Task missing_command_text_still_reaches_a_caller_whose_token_was_cancelled_at_reader_start()
   {
      if(EachSqlLayerTheoryAttribute.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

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
