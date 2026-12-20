using System.Data.Common;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Compze.DbPool;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Fails the next command on one database whose SQL text matches, either with a missing table or with<br/>
/// a deadlock victim's exception from the same database. The failure is injected when the SQL layer assigns the command text.</summary>
///<remarks>Fails one command only. Disposing it before then fails none.</remarks>
public sealed class InjectedDatabaseCommandFailure : IDisposable, IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
   ///<summary>The table the failed command reads, which no database has: the database error identifies it.</summary>
   public const string MissingTable = "compze_specification_injected_failure";

   readonly DatabaseIdentity _identity;
   readonly ExceptionDispatchInfo? _deadlock;
   readonly Func<string, bool> _matches;
   readonly TaskCompletionSource<string> _injected = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly TaskCompletionSource _retried = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly IDisposable _listeners;
   IDisposable? _commands;

   InjectedDatabaseCommandFailure(IReservedDatabase database, Func<string, bool> matches, DbException? deadlock = null)
   {
      _deadlock = deadlock == null ? null : ExceptionDispatchInfo.Capture(deadlock);
      using(var session = database.OpenIndependentSession()) _identity = new DatabaseIdentity(session);
      _matches = matches;
      _listeners = DiagnosticListener.AllListeners.Subscribe(this);
   }

   ///<summary>Fails the first command on <paramref name="database"/> whose SQL text <paramref name="matches"/>.</summary>
   public static InjectedDatabaseCommandFailure FailNextCommand(IReservedDatabase database, Func<string, bool> matches) => new(database, matches);

   ///<summary>Raises the exception <paramref name="database"/> gave a deadlock victim on the next matching command.<br/>
   /// A real deadlock on two other rows supplies the exception, so the server can choose either victim.</summary>
   public static async Task<InjectedDatabaseCommandFailure> InjectDeadlockOnNextCommandAsync(IReservedDatabase database, Func<string, bool> matches) =>
      new(database, matches, await DatabaseDeadlock.GetVictimExceptionAsync(database));

   ///<summary>Completes with the SQL text of the command selected for failure.</summary>
   public Task<string> Injected => _injected.Task;

   ///<summary>Completes when the database gets another command matching the same predicate after the failure.</summary>
   public Task Retried => _retried.Task;

   ///<summary>Identifies the database of a connection: by its driver, its server and its name. Other specifications, of other SQL layers, run<br/>
   /// in the same process at the same time, so a connection of another driver is never this one's database.</summary>
   sealed class DatabaseIdentity(DbConnection session)
   {
      readonly Type _connectionType = session.GetType();
      readonly string _server = session.DataSource;
      readonly string _name = session.Database;

      internal bool Matches(DbConnection connection) =>
         connection.GetType() == _connectionType && connection.DataSource == _server && connection.Database == _name;
   }

   void IObserver<DiagnosticListener>.OnNext(DiagnosticListener listener)
   {
      if(listener.Name == "Compze.Sql.Specifications")
         _commands = listener.Subscribe(this, eventName => eventName == "CommandTextAssigned");
   }

   void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> entry)
   {
      if(_retried.Task.IsCompleted || entry.Value is not DbCommand { Connection: {} connection } command) return;
      if(!_identity.Matches(connection) || !_matches(command.CommandText)) return;
      var original = command.CommandText;
      if(!_injected.TrySetResult(original))
      {
         _retried.TrySetResult();
         return;
      }
      _deadlock?.Throw();
      command.CommandText = $"SELECT 1 FROM {MissingTable}";
   }

   public void OnCompleted() {}
   public void OnError(Exception error) => _injected.TrySetException(error);

   public void Dispose()
   {
      _listeners.Dispose();
      _commands?.Dispose();
   }
}
