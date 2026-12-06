using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using Compze.DbPool;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Holds the next matching endpoint command on a real lock in its database. The database server confirms
/// that the command is waiting. Disposing the blocker closes the session holding the lock.</summary>
public sealed partial class ServerDatabaseCommandBlocker : IAsyncDisposable, IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
   readonly ServerLock _lock;
   readonly Func<string, bool> _matches;
   readonly bool _afterMatchedSql;
   readonly TaskCompletionSource<(int SessionId, DbCommand Command)> _waiter = new(TaskCreationOptions.RunContinuationsAsynchronously);
   IDisposable? _listeners;
   IDisposable? _commands;

   ServerDatabaseCommandBlocker(ServerLock serverLock, Func<string, bool> matches, bool afterMatchedSql)
   {
      _lock = serverLock;
      _matches = matches;
      _afterMatchedSql = afterMatchedSql;
   }

   ///<summary>Holds the first command on <paramref name="database"/> whose assigned SQL text <paramref name="matches"/>. With
   /// <paramref name="afterMatchedSql"/>, the server executes that SQL before waiting. Statements appended later follow the wait.</summary>
   public static async Task<ServerDatabaseCommandBlocker> HoldAsync(IReservedDatabase database, Func<string, bool> matches, bool afterMatchedSql = false)
   {
      var holder = await database.WithSessionsOfTheirOwn()
                                 .WithConnectionSettings(sqlServer: _ => {}, postgreSql: _ => {}, mySql: it => it.AllowUserVariables = true)
                                 .OpenConnectionAsync().ConfigureAwait(false);
      ServerLock serverLock = holder switch
      {
         SqlConnection sqlServer => new SqlServer(sqlServer, database),
         NpgsqlConnection postgreSql => new PostgreSql(postgreSql),
         MySqlConnection mySql => new MySql(mySql),
         _ => throw new InvalidOperationException($"{holder.GetType()} is no connection to a database server.")
      };
      var blocker = new ServerDatabaseCommandBlocker(serverLock, matches, afterMatchedSql);
      try
      {
         if(Convert.ToInt32(await ScalarAsync(serverLock.Holder, serverLock.SqlToTakeTheLock).ConfigureAwait(false), CultureInfo.InvariantCulture) != 1)
            throw new InvalidOperationException("The specification could not take its database lock.");
         blocker._listeners = DiagnosticListener.AllListeners.Subscribe(blocker);
         return blocker;
      }
      catch
      {
         await blocker.DisposeAsync().ConfigureAwait(false);
         throw;
      }
   }

   ///<summary>The executing command, once the server confirms it is waiting on this fixture's lock.</summary>
   public Task<DbCommand> AwaitBlockedAsync(TimeSpan patience) => AwaitLockWaitAsync(blocked: true, patience);
   public Task AwaitNoLongerBlockedAsync(TimeSpan patience) => AwaitLockWaitAsync(blocked: false, patience);

   async Task<DbCommand> AwaitLockWaitAsync(bool blocked, TimeSpan patience)
   {
      using var deadline = new CancellationTokenSource(patience);
      var waiter = await _waiter.Task.WaitAsync(deadline.Token).ConfigureAwait(false);
      await using var read = _lock.Holder.CreateCommand();
      read.CommandText = _lock.SqlCountingBlockedSessions(waiter.SessionId);
      var expectedCount = blocked ? 1 : 0;
      while(Convert.ToInt32(await read.ExecuteScalarAsync(deadline.Token).ConfigureAwait(false), CultureInfo.InvariantCulture) != expectedCount)
         await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token).ConfigureAwait(false);
      return waiter.Command;
   }

   ///<summary>Ends only the database session blocked on this fixture's lock, to exercise connection loss under a live endpoint.</summary>
   public async Task DisconnectBlockedSessionAsync() => await _lock.DisconnectAsync((await _waiter.Task.ConfigureAwait(false)).SessionId).ConfigureAwait(false);

   static async Task<object?> ScalarAsync(DbConnection connection, string sql)
   {
      await using var command = connection.CreateCommand();
      command.CommandText = sql;
      return await command.ExecuteScalarAsync().ConfigureAwait(false);
   }

   void IObserver<DiagnosticListener>.OnNext(DiagnosticListener listener)
   {
      if(listener.Name == "Compze.Sql.Specifications")
         _commands = listener.Subscribe(this, eventName => eventName == "CommandTextAssigned");
   }

   void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> entry)
   {
      if(_waiter.Task.IsCompleted || entry.Value is not DbCommand { Connection: {} connection } command) return;
      if(!_lock.SharesDatabaseWith(connection)) return;
      if(_matches(command.CommandText) && _waiter.TrySetResult((_lock.SessionId(connection), command)))
         command.CommandText = _afterMatchedSql
                                  ? command.CommandText.TrimEnd().TrimEnd(';') + "; " + _lock.SqlToWaitForTheLock
                                  : _lock.SqlToWaitForTheLock + command.CommandText;
   }

   public void OnCompleted() {}
   public void OnError(Exception error) => _waiter.TrySetException(error);

   public async ValueTask DisposeAsync()
   {
      _listeners?.Dispose();
      _commands?.Dispose();
      await _lock.DisposeAsync().ConfigureAwait(false);
   }
}
