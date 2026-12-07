using System.Data.Common;
using System.Diagnostics;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Captures the open connection used by a particular command during a fixture's synchronous setup.
/// Commands run by other fixtures on other threads cannot supply its connection.</summary>
public sealed class ConnectionOfADatabaseCommand : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
   readonly int _fixtureThread = Environment.CurrentManagedThreadId;
   readonly Func<DbCommand, bool> _matches;
   DbConnection? _connection;
   IDisposable? _commands;

   ConnectionOfADatabaseCommand(Func<DbCommand, bool> matches) => _matches = matches;

   public static DbConnection During(Action setup, Func<DbCommand, bool> matches)
   {
      var capture = new ConnectionOfADatabaseCommand(matches);
      using var listeners = DiagnosticListener.AllListeners.Subscribe(capture);
      try
      {
         setup();
         return capture._connection ?? throw new InvalidOperationException("The fixture did not run its expected database command.");
      }
      finally
      {
         capture._commands?.Dispose();
      }
   }

   void IObserver<DiagnosticListener>.OnNext(DiagnosticListener listener)
   {
      if(listener.Name == "Compze.Sql.Specifications")
         _commands = listener.Subscribe(this, eventName => eventName == "CommandTextAssigned");
   }

   void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> entry)
   {
      if(Environment.CurrentManagedThreadId == _fixtureThread && entry.Value is DbCommand command && _matches(command))
         _connection = command.Connection;
   }

   public void OnCompleted() {}
   public void OnError(Exception error) => throw new InvalidOperationException("Observing the fixture's database command failed.", error);
}
