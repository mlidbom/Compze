using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.MicrosoftSql.Connections;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

///<summary>What a specification that cancels a command at SqlClient's BeginExecute, through <see cref="CancelSqlClientCommandAtBeginExecute"/>,<br/>
/// leaves to the specifications that run beside it in the same test process.</summary>
///<remarks>SqlClient garbles the commands it writes while its EventSource is enabled or disabled: see <see cref="CancelSqlClientCommandAtBeginExecute"/>.</remarks>
public class Cancelling_a_command_at_SqlClients_BeginExecute : UniversalTestBase
{
   [PCT] public async Task neither_enables_nor_disables_SqlClients_EventSource()
   {
      if(TestEnv.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

      await using var database = DomainDatabaseOnTheCurrentSqlLayer.Named(nameof(Cancelling_a_command_at_SqlClients_BeginExecute));
      var pool = database.Container.Resolve<IMsSqlConnectionPool>();
      await pool.ExecuteNonQueryAsync("SELECT 1"); //SqlClient creates its EventSource as it runs its first command.
      var sqlClientsEventSource = EventSource.GetSources().Single(it => it.Name == CancelSqlClientCommandAtBeginExecute.SqlClientsEventSourceName);
      var commandsItReceived = new ConcurrentQueue<EventCommand>();
      sqlClientsEventSource.EventCommandExecuted += Received;
      commandsItReceived.Clear(); //Subscribing replays the commands an EventSource deferred until it was constructed.
      try
      {
         using var cancellation = new CancellationTokenSource();
         await InvokingAsync(() => pool.UseCommandAsync(async command =>
         {
            command.CommandText = "SELECT 1";
            await using var reader = await CancelSqlClientCommandAtBeginExecute.During(cancellation, command.ExecuteReaderAsync);
            return reader.HasRows;
         }, cancellation.Token)).Must().ThrowAsync<OperationCanceledException>();
      }
      finally
      {
         sqlClientsEventSource.EventCommandExecuted -= Received;
      }

      commandsItReceived.Must().Satisfy(it => it.IsEmpty);

      void Received(object? _, EventCommandEventArgs command) => commandsItReceived.Enqueue(command.Command);
   }
}
