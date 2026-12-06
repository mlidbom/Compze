using System.Data.Common;
using System.Diagnostics;
using Compze.DbPool;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Fails the next command on one database whose SQL text matches, as a database fails a command naming a table it<br/>
/// doesn't have: an error no retry can heal. Lets a specification see what the code it specifies does when its database<br/>
/// fails, on every SQL layer: it replaces the command's text as Compze's SQL layers report assigning it.</summary>
///<remarks>Fails one command only. Disposing it before then fails none.</remarks>
public sealed class InjectedDatabaseCommandFailure : IDisposable, IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
   ///<summary>The table the failed command reads, which no database has: the error the database answers with names it.</summary>
   public const string MissingTable = "compze_specification_injected_failure";

   readonly DatabaseIdentity _database;
   readonly Func<string, bool> _matches;
   readonly TaskCompletionSource<string> _injected = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly IDisposable _listeners;
   IDisposable? _commands;

   InjectedDatabaseCommandFailure(IReservedDatabase database, Func<string, bool> matches)
   {
      using(var session = database.OpenASessionOfItsOwn()) _database = new DatabaseIdentity(session);
      _matches = matches;
      _listeners = DiagnosticListener.AllListeners.Subscribe(this);
   }

   ///<summary>Fails the first command on <paramref name="database"/> whose SQL text <paramref name="matches"/>.</summary>
   public static InjectedDatabaseCommandFailure OfTheNextCommand(IReservedDatabase database, Func<string, bool> matches) => new(database, matches);

   ///<summary>Completes with the SQL text the failed command had, once it has been replaced.</summary>
   public Task<string> Injected => _injected.Task;

   ///<summary>Tells the database a connection is to: by its driver, its server and its name. Other specifications, of other SQL layers, run<br/>
   /// in the same process at the same time, so a connection of another driver is never this one's database.</summary>
   sealed class DatabaseIdentity(DbConnection session)
   {
      readonly Type _connectionType = session.GetType();
      readonly string _server = session.DataSource;
      readonly string _name = session.Database;

      internal bool IsTheDatabaseOf(DbConnection connection) =>
         connection.GetType() == _connectionType && connection.DataSource == _server && connection.Database == _name;
   }

   void IObserver<DiagnosticListener>.OnNext(DiagnosticListener listener)
   {
      if(listener.Name == "Compze.Sql.Specifications")
         _commands = listener.Subscribe(this, eventName => eventName == "CommandTextAssigned");
   }

   void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> entry)
   {
      if(_injected.Task.IsCompleted || entry.Value is not DbCommand { Connection: {} connection } command) return;
      if(!_database.IsTheDatabaseOf(connection) || !_matches(command.CommandText)) return;
      var original = command.CommandText;
      if(_injected.TrySetResult(original)) command.CommandText = $"SELECT 1 FROM {MissingTable}";
   }

   public void OnCompleted() {}
   public void OnError(Exception error) => _injected.TrySetException(error);

   public void Dispose()
   {
      _listeners.Dispose();
      _commands?.Dispose();
   }
}
