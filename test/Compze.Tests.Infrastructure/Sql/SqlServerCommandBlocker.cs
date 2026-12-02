using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient.Diagnostics;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Holds the next matching SqlClient command on a real table lock. The command is selected through
/// SqlClient diagnostics before execution. <see cref="AwaitBlockedAsync"/> returns when SQL Server itself reports
/// the lock wait. Disposing this object releases the lock and the connection's temporary table.</summary>
public sealed class SqlServerCommandBlocker : IAsyncDisposable, IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
   readonly SqlConnection _holder;
   readonly Func<string, bool> _matches;
   readonly string _table = "##CompzeWait" + Guid.NewGuid().ToString("N");
   readonly TaskCompletionSource<int> _waiter = new(TaskCreationOptions.RunContinuationsAsynchronously);
   IDisposable? _listeners;
   IDisposable? _commands;

   SqlServerCommandBlocker(SqlConnection holder, Func<string, bool> matches)
   {
      _holder = holder;
      _matches = matches;
   }

   public static async Task<SqlServerCommandBlocker> HoldAsync(string connectionString, Func<string, bool> matches)
   {
      var holder = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
      var blocker = new SqlServerCommandBlocker(holder, matches);
      try
      {
         await holder.OpenAsync().ConfigureAwait(false);
         await using var take = holder.CreateCommand();
         take.CommandText = $"CREATE TABLE {blocker._table} (Value int); INSERT INTO {blocker._table} VALUES (1); BEGIN TRANSACTION; UPDATE {blocker._table} SET Value = 2;";
         await take.ExecuteNonQueryAsync().ConfigureAwait(false);
         blocker._listeners = DiagnosticListener.AllListeners.Subscribe(blocker);
         return blocker;
      }
      catch
      {
         await blocker.DisposeAsync().ConfigureAwait(false);
         throw;
      }
   }

   public async Task AwaitBlockedAsync(TimeSpan patience)
   {
      using var deadline = new CancellationTokenSource(patience);
      var waiter = await _waiter.Task.WaitAsync(deadline.Token).ConfigureAwait(false);
      await using var read = _holder.CreateCommand();
      read.CommandText = "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE session_id = @waiter AND blocking_session_id = @@SPID";
      read.Parameters.AddWithValue("@waiter", waiter);
      while((int)(await read.ExecuteScalarAsync(deadline.Token).ConfigureAwait(false))! == 0)
         await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token).ConfigureAwait(false);
   }

   void IObserver<DiagnosticListener>.OnNext(DiagnosticListener listener)
   {
      if(listener.Name == "SqlClientDiagnosticListener")
         _commands = listener.Subscribe(this, eventName => eventName == SqlClientCommandBefore.Name);
   }

   void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> entry)
   {
      if(entry.Value is not SqlClientCommandBefore { Command: var command } || command.Connection is not {} connection
         || connection.Database != _holder.Database || !_matches(command.CommandText) || !_waiter.TrySetResult(connection.ServerProcessId)) return;
      command.CommandText = $"DECLARE @compzeWait int; SELECT @compzeWait = Value FROM {_table} WITH (READCOMMITTEDLOCK); " + command.CommandText;
   }

   public void OnCompleted() {}
   public void OnError(Exception error) => _waiter.TrySetException(error);

   public async ValueTask DisposeAsync()
   {
      _listeners?.Dispose();
      _commands?.Dispose();
      await _holder.DisposeAsync().ConfigureAwait(false);
   }
}
