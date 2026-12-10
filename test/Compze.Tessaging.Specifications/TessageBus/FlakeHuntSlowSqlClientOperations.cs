using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.Internals.Logging;
using Microsoft.Data.SqlClient.Diagnostics;

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>hack: flake-hunt instrumentation, never merged. Logs, as a warning in the log of the test that ran it, each SqlClient<br/>
/// connection open and command that took longer than <see cref="Slow"/>, from SqlClient's diagnostic events, which leave its<br/>
/// EventSource alone.</summary>
static class FlakeHuntSlowSqlClientOperations
{
   static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(500);
   static int _subscribed;
   static readonly ConcurrentDictionary<Guid, (long Started, string What)> InProgress = new();

   internal static void EnsureSubscribed()
   {
      if(Interlocked.Exchange(ref _subscribed, 1) == 0) DiagnosticListener.AllListeners.Subscribe(new AllListenersObserver());
   }

   static void Began(Guid operationId, string what) => InProgress[operationId] = (Stopwatch.GetTimestamp(), what);

   static void Ended(Guid operationId, string how)
   {
      if(!InProgress.TryRemove(operationId, out var operation)) return;
      var took = Stopwatch.GetElapsedTime(operation.Started);
      if(took > Slow)
         CompzeLogger.For(typeof(FlakeHuntSlowSqlClientOperations)).Warning($"FLAKE-HUNT slow SqlClient operation: {took.TotalMilliseconds:F0} ms, {how}: {operation.What}");
   }

   static string Shortened(string? text) => text == null ? "" : text.Length > 300 ? text[..300] : text.ReplaceLineEndings(" ");

   sealed class AllListenersObserver : IObserver<DiagnosticListener>
   {
      public void OnNext(DiagnosticListener listener)
      {
         if(listener.Name == "SqlClientDiagnosticListener") listener.Subscribe(new SqlClientObserver());
      }

      public void OnCompleted() {}
      public void OnError(Exception error) {}
   }

   sealed class SqlClientObserver : IObserver<KeyValuePair<string, object?>>
   {
      public void OnNext(KeyValuePair<string, object?> value)
      {
         switch(value.Value)
         {
            case SqlClientConnectionOpenBefore before:
               Began(before.OperationId, $"open of a connection to {before.Connection?.DataSource}/{before.Connection?.Database} on thread {Environment.CurrentManagedThreadId}");
               break;
            case SqlClientConnectionOpenAfter after:
               Ended(after.OperationId, $"opened, client connection id {after.ConnectionId}");
               break;
            case SqlClientConnectionOpenError error:
               Ended(error.OperationId, $"failed with {error.Exception.GetType().Name}: {error.Exception.Message}");
               break;
            case SqlClientCommandBefore before:
               Began(before.OperationId, $"{before.Operation} on {before.Command.Connection?.Database}, client connection id {before.ConnectionId}, thread {Environment.CurrentManagedThreadId}, transaction {System.Transactions.Transaction.Current?.TransactionInformation.LocalIdentifier ?? "none"}: {Shortened(before.Command.CommandText)}");
               break;
            case SqlClientCommandAfter after:
               Ended(after.OperationId, "completed");
               break;
            case SqlClientCommandError error:
               Ended(error.OperationId, $"failed with {error.Exception.GetType().Name}: {error.Exception.Message}");
               break;
         }
      }

      public void OnCompleted() {}
      public void OnError(Exception error) {}
   }
}
