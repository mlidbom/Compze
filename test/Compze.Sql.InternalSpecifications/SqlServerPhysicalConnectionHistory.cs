using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient.Diagnostics;
using Xunit;

namespace Compze.Sql.InternalSpecifications;

///<summary>wip: a probe of the hunt for SQL Server statements that arrive garbled. Records what SqlClient's diagnostic events tell of each<br/>
/// physical connection, by its ClientConnectionId, and writes the history of a connection to a file when a command on it fails with garbage<br/>
/// the server could not parse: who used the connection before, and what they did last.</summary>
static class SqlServerPhysicalConnectionHistory
{
   const int EntriesKeptPerConnection = 60;
   static readonly ConcurrentDictionary<Guid, ConcurrentQueue<string>> OfEachConnection = new();
   static readonly Stopwatch SinceStart = Stopwatch.StartNew();
   static readonly string Folder = Path.Combine(Environment.GetEnvironmentVariable("COMPZE_TEST_DIAGNOSTICS_DIRECTORY") ?? Path.GetTempPath(), "sql-physical-connection-history");

#pragma warning disable CA2255 //wip: a probe of a hunt, started as the test assembly loads.
   [ModuleInitializer] internal static void Listen()
   {
      if(Environment.GetEnvironmentVariable("COMPZE_SQL_CONNECTION_HISTORY") == "1") DiagnosticListener.AllListeners.Subscribe(new ListenersObserver());
   }
#pragma warning restore CA2255

   static void Record(Guid? connection, string what)
   {
      if(connection is not {} id) return;
      var entries = OfEachConnection.GetOrAdd(id, _ => new ConcurrentQueue<string>());
      entries.Enqueue($"{SinceStart.Elapsed.TotalMilliseconds,10:F1} ms T{Environment.CurrentManagedThreadId,-4} {what} [{TestContext.Current.Test?.TestDisplayName ?? "no test"}]");
      while(entries.Count > EntriesKeptPerConnection) entries.TryDequeue(out _);
   }

   static string Text(string? commandText) => (commandText ?? "").ReplaceLineEndings(" ") is var text && text.Length > 160 ? text[..160] + "…" : (commandText ?? "").ReplaceLineEndings(" ");

   static bool IsGarbage(Exception exception) =>
      exception.Message.Contains("Incorrect syntax near", StringComparison.Ordinal) || exception.Message.Contains("TDS", StringComparison.Ordinal);

   static void WriteTheHistoryOf(Guid connection, Exception exception)
   {
      Directory.CreateDirectory(Folder);
      var file = Path.Combine(Folder, $"{Environment.ProcessId}-{DateTime.Now:HHmmss.fff}-{connection}.txt");
      var history = OfEachConnection.TryGetValue(connection, out var entries) ? entries.ToArray() : [];
      File.WriteAllText(file, $"{exception}\n\nThe history of physical connection {connection}:\n{string.Join("\n", history)}\n");
   }

   sealed class ListenersObserver : IObserver<DiagnosticListener>
   {
      public void OnNext(DiagnosticListener listener)
      {
         if(listener.Name == "SqlClientDiagnosticListener") listener.Subscribe(new EventsObserver());
      }

      public void OnCompleted() {}
      public void OnError(Exception error) {}
   }

   sealed class EventsObserver : IObserver<KeyValuePair<string, object?>>
   {
      public void OnNext(KeyValuePair<string, object?> diagnosticEvent)
      {
         switch(diagnosticEvent.Value)
         {
            case SqlClientConnectionOpenAfter opened:
               Record(opened.ConnectionId, $"opened SqlConnection {RuntimeHelpers.GetHashCode(opened.Connection):x8}");
               break;
            case SqlClientCommandBefore before:
               Record(before.ConnectionId, $"command {RuntimeHelpers.GetHashCode(before.Command):x8} on {RuntimeHelpers.GetHashCode(before.Command.Connection):x8} begins, transaction {before.TransactionId}, {before.Operation}: {Text(before.Command.CommandText)}");
               break;
            case SqlClientCommandAfter after:
               Record(after.ConnectionId, $"command {RuntimeHelpers.GetHashCode(after.Command):x8} ends");
               break;
            case SqlClientCommandError error:
               Record(error.ConnectionId, $"command {RuntimeHelpers.GetHashCode(error.Command):x8} fails: {error.Exception.GetType().Name}: {Text(error.Exception.Message)}");
               if(error.ConnectionId is {} connection && IsGarbage(error.Exception)) WriteTheHistoryOf(connection, error.Exception);
               break;
            case SqlClientConnectionCloseBefore closing:
               Record(closing.ConnectionId, $"closing SqlConnection {RuntimeHelpers.GetHashCode(closing.Connection):x8}");
               break;
            case SqlClientConnectionCloseAfter closed:
               Record(closed.ConnectionId, $"closed SqlConnection {RuntimeHelpers.GetHashCode(closed.Connection):x8}");
               break;
            case SqlClientConnectionCloseError closeFailed:
               Record(closeFailed.ConnectionId, $"close of SqlConnection {RuntimeHelpers.GetHashCode(closeFailed.Connection):x8} fails: {Text(closeFailed.Exception.Message)}");
               break;
         }
      }

      public void OnCompleted() {}
      public void OnError(Exception error) {}
   }
}
