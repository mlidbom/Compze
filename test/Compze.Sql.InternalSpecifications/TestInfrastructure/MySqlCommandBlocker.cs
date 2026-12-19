using System.Diagnostics;
using System.Globalization;
using Compze.DbPool;
using Compze.DbPool.MySql;
using MySqlConnector;

namespace Compze.Sql.InternalSpecifications.TestInfrastructure;

///<summary>Holds the next command on a MySQL database whose SQL text matches, after the server has run that SQL, on a user lock that a<br/>
/// session of its own holds: lets a specification act while the command is under way on the server. Disposing it closes the session<br/>
/// holding the lock, which lets the command go on.</summary>
///<remarks>It finds the command through the <see cref="DiagnosticListener"/> that Compze.Sql's<br/>
/// <see cref="Compze.Internals.Sql.Common.Commands.DbCommandBX.SetCommandText{TCommand}"/> writes to as it sets a command's SQL, and appends the<br/>
/// wait for the lock to it.</remarks>
sealed class MySqlCommandBlocker : IAsyncDisposable, IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
   //todo: Compze's Compze.Tests.Infrastructure has the original, ServerDatabaseCommandBlocker, for every sql layer. A copy of what the
   //   MySQL specification uses keeps Compze.Sql's specifications free of Compze's test infrastructure.

   readonly MySqlConnection _holder;
   readonly Func<string, bool> _matches;
   readonly string _lock = "compze-spec-" + Guid.NewGuid().ToString("N");
   readonly TaskCompletionSource<int> _waitingSession = new(TaskCreationOptions.RunContinuationsAsynchronously);
   IDisposable? _listeners;
   IDisposable? _commands;

   MySqlCommandBlocker(MySqlConnection holder, Func<string, bool> matches)
   {
      _holder = holder;
      _matches = matches;
   }

   ///<summary>Holds the first command on <paramref name="database"/> whose SQL text <paramref name="matches"/>, after the server has run that<br/>
   /// SQL. Statements appended to the command later follow the wait.</summary>
   internal static async Task<MySqlCommandBlocker> HoldAsync(IReservedDatabase database, Func<string, bool> matches)
   {
      var holder = await ((IReservedDatabase<MySqlConnection>)database).WithConnectionSettings(it =>
                                                                       {
                                                                          it.Pooling = false;
                                                                          it.AutoEnlist = false;
                                                                       })
                                                                       .OpenConnectionAsync();
      var blocker = new MySqlCommandBlocker(holder, matches);
      try
      {
         if(Convert.ToInt32(await ScalarAsync(holder, $"SELECT GET_LOCK('{blocker._lock}', 0)"), CultureInfo.InvariantCulture) != 1)
            throw new InvalidOperationException("The specification could not take its database lock.");
         blocker._listeners = DiagnosticListener.AllListeners.Subscribe(blocker);
         return blocker;
      }
      catch
      {
         await blocker.DisposeAsync();
         throw;
      }
   }

   ///<summary>Returns once the server confirms that the held command waits for this blocker's lock.</summary>
   internal async Task AwaitBlockedAsync(TimeSpan patience)
   {
      using var deadline = new CancellationTokenSource(patience);
      var waiter = await _waitingSession.Task.WaitAsync(deadline.Token);
      var countingTheBlockedSession = $"SELECT COUNT(*) FROM information_schema.processlist WHERE id = {waiter} AND state = 'User lock' AND LOCATE('{_lock}', info) > 0 AND IS_USED_LOCK('{_lock}') = CONNECTION_ID()";
      while(Convert.ToInt32(await ScalarAsync(_holder, countingTheBlockedSession, deadline.Token), CultureInfo.InvariantCulture) != 1)
         await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token);
   }

   ///<summary>Waits for the lock, and then gives it back. <c>DO</c> contributes no result set.</summary>
   string SqlWaitingForTheLock => $"DO RELEASE_LOCK(IF(GET_LOCK('{_lock}', -1) = 1, '{_lock}', NULL)); ";

   static async Task<object?> ScalarAsync(MySqlConnection connection, string sql, CancellationToken cancellationToken = default)
   {
      await using var command = connection.CreateCommand();
      command.CommandText = sql;
      return await command.ExecuteScalarAsync(cancellationToken);
   }

   void IObserver<DiagnosticListener>.OnNext(DiagnosticListener listener)
   {
      if(listener.Name == "Compze.Sql.Specifications")
         _commands = listener.Subscribe(this, eventName => eventName == "CommandTextAssigned");
   }

   void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> entry)
   {
      if(_waitingSession.Task.IsCompleted || entry.Value is not MySqlCommand { Connection: {} connection } command) return;
      if(connection.DataSource != _holder.DataSource || connection.Database != _holder.Database) return;
      if(_matches(command.CommandText) && _waitingSession.TrySetResult(connection.ServerThread))
         command.CommandText = command.CommandText.TrimEnd().TrimEnd(';') + "; " + SqlWaitingForTheLock;
   }

   void IObserver<DiagnosticListener>.OnCompleted() {}
   void IObserver<DiagnosticListener>.OnError(Exception error) => _waitingSession.TrySetException(error);
   void IObserver<KeyValuePair<string, object?>>.OnCompleted() {}
   void IObserver<KeyValuePair<string, object?>>.OnError(Exception error) => _waitingSession.TrySetException(error);

   public async ValueTask DisposeAsync()
   {
      _listeners?.Dispose();
      _commands?.Dispose();
      await _holder.DisposeAsync();
   }
}
