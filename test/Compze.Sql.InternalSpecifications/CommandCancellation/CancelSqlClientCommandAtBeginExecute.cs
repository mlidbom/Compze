using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.Runtime.CompilerServices;
using Compze.Contracts;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

///<summary>Cancels a SQL Server command on the thread that starts it, at SqlClient's BeginExecute event: SqlClient has registered its<br/>
/// cancellation callback and has yet to acquire the TDS session that will send the command.</summary>
///<remarks>SqlClient raises BeginExecute through its EventSource, which a <see cref="SqlClientsExecutionTrace"/> enables as the test assembly<br/>
/// loads, before any specification runs a command, and which stays enabled for the life of the test process.</remarks>
///<remarks>Why the EventSource is never enabled or disabled while specifications run: SqlClient writes a request's headers differently while<br/>
/// its EventSource is enabled, with a trace header, and reads whether it is twice as it writes them: once to size them, and once to write<br/>
/// them. A command written as another thread enabled or disabled the EventSource reached SQL Server garbled: "Incorrect syntax near" a<br/>
/// character of the trace header's activity id, or "The TDS headers contained errors". A listener of each cancellation's own, created and<br/>
/// disposed around its command until 2026-12-07, garbled the commands of the specifications running beside it, about once in a hundred<br/>
/// runs of this test project.</remarks>
static class CancelSqlClientCommandAtBeginExecute
{
   internal const string SqlClientsEventSourceName = "Microsoft.Data.SqlClient.EventSource";

   static SqlClientsExecutionTrace? _executionTrace;

   ///<summary>Enables SqlClient's EventSource for the life of the test process, as the test assembly loads: before any specification runs a command.</summary>
   [ModuleInitializer] internal static void EnableSqlClientsEventSource()
   {
      //todo: SqlClient 6.1.3's TdsParser.WriteRPCBatchHeaders reads SqlClientEventSource.Log.IsEnabled() twice: to size a request's headers,
      //   and to decide whether to write its trace header. So a listener that enables or disables SqlClient's EventSource while another thread
      //   writes a command garbles that command. Once a SqlClient release reads it once, the listener may be one of each cancellation's own again.
      _executionTrace = new SqlClientsExecutionTrace();
   }

   ///<summary>Starts a command on this thread with <paramref name="startCommand"/>, and cancels <paramref name="cancellation"/> at SqlClient's<br/>
   /// BeginExecute event for it.</summary>
   internal static TResult During<TResult>(CancellationTokenSource cancellation, Func<CancellationToken, TResult> startCommand) =>
      _executionTrace!.CancelsAtBeginExecute(cancellation, startCommand);

   ///<summary>Runs <paramref name="run"/>, and cancels <paramref name="cancellation"/> at SqlClient's BeginExecute event for the first command on<br/>
   /// the database <paramref name="databaseName"/>, whichever thread starts it: for commands that <paramref name="run"/> starts after an await.<br/>
   /// No other code may run commands on the database meanwhile.</summary>
   internal static Task<TResult> OfTheFirstCommandOn<TResult>(string databaseName, CancellationTokenSource cancellation, Func<CancellationToken, Task<TResult>> run) =>
      _executionTrace!.CancelsAtTheFirstBeginExecuteOn(databaseName, cancellation, run);

   ///<summary>Listens to SqlClient's execution trace, whose BeginExecute event SqlClient raises on the thread that starts a command. It stays<br/>
   /// registered with the EventSource infrastructure, which keeps it, for the life of the process.</summary>
   sealed class SqlClientsExecutionTrace : EventListener
   {
      const EventKeywords ExecutionTrace = (EventKeywords)1;

      readonly ThreadLocal<CancellationTokenSource?> _cancellationOfTheCommandThisThreadStarts = new();
      readonly ConcurrentDictionary<string, Action> _cancelTheFirstCommandOnADatabase = new();

      ///<summary>Starts a command on this thread with <paramref name="startCommand"/>, and cancels <paramref name="cancellation"/> at SqlClient's<br/>
      /// BeginExecute event for it.</summary>
      internal TResult CancelsAtBeginExecute<TResult>(CancellationTokenSource cancellation, Func<CancellationToken, TResult> startCommand)
      {
         _cancellationOfTheCommandThisThreadStarts.Value = cancellation;
         try
         {
            return startCommand(cancellation.Token);
         }
         finally
         {
            _cancellationOfTheCommandThisThreadStarts.Value = null;
         }
      }

      ///<summary>Runs <paramref name="run"/>, and cancels <paramref name="cancellation"/> at SqlClient's BeginExecute event for the first command on<br/>
      /// the database <paramref name="databaseName"/>.</summary>
      internal async Task<TResult> CancelsAtTheFirstBeginExecuteOn<TResult>(string databaseName, CancellationTokenSource cancellation, Func<CancellationToken, Task<TResult>> run)
      {
         Action cancel = cancellation.Cancel;
         Contract.State.Assert(_cancelTheFirstCommandOnADatabase.TryAdd(databaseName, cancel), $"Another cancellation awaits the first command on {databaseName}.");
         try
         {
            return await run(cancellation.Token);
         }
         finally
         {
            _cancelTheFirstCommandOnADatabase.TryRemove(KeyValuePair.Create(databaseName, cancel));
         }
      }

      protected override void OnEventSourceCreated(EventSource eventSource)
      {
         if(eventSource.Name == SqlClientsEventSourceName) EnableEvents(eventSource, EventLevel.Informational, ExecutionTrace);
      }

      protected override void OnEventWritten(EventWrittenEventArgs eventData)
      {
         //hack: SqlClient raises BeginExecute between registering cancellation and acquiring the TDS session. See dev_docs/hacks-and-fragile-ways.md.
         if(eventData.EventName != "BeginExecute") return;
         _cancellationOfTheCommandThisThreadStarts.Value?.Cancel();
         if(eventData.Payload![eventData.PayloadNames!.IndexOf("database")] is string database
         && _cancelTheFirstCommandOnADatabase.TryRemove(database, out var cancelTheFirstCommand))
            cancelTheFirstCommand();
      }

      public override void Dispose()
      {
         base.Dispose();
         _cancellationOfTheCommandThisThreadStarts.Dispose();
      }
   }
}
