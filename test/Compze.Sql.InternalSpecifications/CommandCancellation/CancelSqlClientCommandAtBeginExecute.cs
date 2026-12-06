using System.Diagnostics.Tracing;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

///<summary>Cancels a SQL Server command on the thread that starts it, at SqlClient's BeginExecute event.<br/>
/// The driver has registered its cancellation callback and has yet to acquire the TDS session that will send the command.</summary>
sealed class CancelSqlClientCommandAtBeginExecute : EventListener
{
   const EventKeywords ExecutionTrace = (EventKeywords)1;
   readonly Thread _executingThread = Thread.CurrentThread;
   readonly CancellationTokenSource _cancellation;

   CancelSqlClientCommandAtBeginExecute(CancellationTokenSource cancellation) => _cancellation = cancellation;

   internal static TResult During<TResult>(CancellationTokenSource cancellation, Func<CancellationToken, TResult> startCommand)
   {
      using var listener = new CancelSqlClientCommandAtBeginExecute(cancellation);
      return startCommand(cancellation.Token);
   }

   protected override void OnEventSourceCreated(EventSource eventSource)
   {
      if(eventSource.Name == "Microsoft.Data.SqlClient.EventSource")
         EnableEvents(eventSource, EventLevel.Informational, ExecutionTrace);
   }

   protected override void OnEventWritten(EventWrittenEventArgs eventData)
   {
      //hack: SqlClient raises BeginExecute between registering cancellation and acquiring the TDS session. See dev_docs/hacks-and-fragile-ways.md.
      if(eventData.EventName == "BeginExecute" && Thread.CurrentThread == _executingThread)
         _cancellation.Cancel();
   }
}
