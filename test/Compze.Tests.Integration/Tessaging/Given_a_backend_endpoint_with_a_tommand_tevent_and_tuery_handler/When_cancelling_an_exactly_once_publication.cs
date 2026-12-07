using System.Transactions;
using System.Diagnostics.Tracing;
using Microsoft.Data.SqlClient;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class When_cancelling_an_exactly_once_publication : EndpointHostTestBase
{
   [PCT] public async Task the_publication_blocked_behind_an_uncommitted_publication_reaches_neither_observers_nor_remote_handlers()
   {
      var publisher = BackendEndPoint.ServiceLocator.Resolve<IIndependentTeventPublisher>();
      await BackendEndPoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async first =>
      {
         await first.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(new MyTaggregateTevent.Created(EntityId.New()));
         using var separateTransaction = new TransactionScope(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);
         using var cancellation = new CancellationTokenSource();
         using var timing = new CancelInsideSqlClient();
         CancelInsideSqlClient.Publication.Value = cancellation;
         var blocked = publisher.PublishAsync(new MyTaggregateTevent.Created(EntityId.New()), cancellation.Token);
         await MyLocalTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2);
         CancelInsideSqlClient.Publication.Value = null;
         await timing.Hit.Task.WaitAsync(TimeSpan.FromSeconds(4));
         if(await Task.WhenAny(blocked, Task.Delay(1500)) != blocked)
         {
            var settings = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING")) { Enlist = false };
            await using var connection = new SqlConnection(settings.ConnectionString);
            await connection.OpenAsync();
            using var command = connection.CreateCommand();
            command.CommandText = """
                 SELECT req.session_id, req.blocking_session_id, req.wait_type, req.wait_time, db_name(req.database_id), SUBSTRING(batch.text,req.statement_start_offset/2+1, 200)
                 FROM sys.dm_exec_requests req CROSS APPLY sys.dm_exec_sql_text(req.sql_handle) batch
                 WHERE req.blocking_session_id > 0 AND batch.text LIKE '%DECLARE @assigned bigint%'
                 """;
            await using var reader = await command.ExecuteReaderAsync();
            var waits = new List<string>();
            while(await reader.ReadAsync()) waits.Add(string.Join(" | ", Enumerable.Range(0, 6).Select(i => reader.GetValue(i))));
            throw new Exception("Pending after SqlClient lost cancellation. SQL requests: " + string.Join(" / ", waits));
         }
         var cancelled = await InvokingAsync(() => blocked.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<OperationCanceledException>();
         cancelled.Which.CancellationToken.Must().Be(cancellation.Token);
      });

      await publisher.PublishAsync(new MyTaggregateTevent.Created(EntityId.New()));
      await MyRemoteTaggregateTeventHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      await Host.DisposeAsync();
      MyTaggregateTeventBackendObserverThreadGate.Passed.Must().Be(2);
      MyRemoteTaggregateTeventHandlerThreadGate.Passed.Must().Be(2);
   }
}

file sealed class CancelInsideSqlClient : EventListener
{
   internal static readonly AsyncLocal<CancellationTokenSource?> Publication = new();
   internal readonly TaskCompletionSource Hit = new(TaskCreationOptions.RunContinuationsAsynchronously);

   protected override void OnEventSourceCreated(EventSource source)
   {
      if(source.Name == "System.Threading.Tasks.TplEventSource") EnableEvents(source, EventLevel.Informational, (EventKeywords)8);
   }

   protected override void OnEventWritten(EventWrittenEventArgs eventData)
   {
      if(Publication.Value is not {} cancellation || cancellation.IsCancellationRequested || eventData.EventName != "TraceOperationBegin") return;
      if(eventData.Payload?[1] is not string operation || !operation.StartsWith("TaskFactory.FromAsync: <InternalExecuteReaderAsync>", StringComparison.Ordinal)) return;
      cancellation.Cancel();
      Hit.TrySetResult();
   }
}
