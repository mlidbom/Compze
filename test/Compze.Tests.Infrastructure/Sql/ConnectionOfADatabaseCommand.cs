using System.Data.Common;
using System.Diagnostics;
using Compze.Threading.Tasks;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Captures the open connection used by a particular command during a fixture's setup, synchronous or asynchronous.
/// Commands run by other fixtures, on other threads or in asynchronous flows of their own, cannot supply its connection.</summary>
public sealed class ConnectionOfADatabaseCommand : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
   ///<summary>The capture of the asynchronous setup whose flow this is, if any: <see cref="DuringAsync"/> sets it, and what the setup awaits<br/>
   /// and starts carries it.</summary>
   static readonly AsyncLocal<ConnectionOfADatabaseCommand?> TheCaptureOfThisFlow = new();

   ///<summary>The thread of a synchronous setup: null for an asynchronous one, which <see cref="TheCaptureOfThisFlow"/> follows instead.</summary>
   readonly int? _fixtureThread;
   readonly Func<DbCommand, bool> _matches;
   DbConnection? _connection;
   IDisposable? _commands;

   ConnectionOfADatabaseCommand(Func<DbCommand, bool> matches, int? fixtureThread)
   {
      _matches = matches;
      _fixtureThread = fixtureThread;
   }

   public static DbConnection During(Action setup, Func<DbCommand, bool> matches)
   {
      var capture = new ConnectionOfADatabaseCommand(matches, Environment.CurrentManagedThreadId);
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

   ///<summary>As <see cref="During"/>, for a setup that awaits: a command <paramref name="setup"/> runs, on whichever thread, and what it starts<br/>
   /// runs, can supply the connection.</summary>
   public static async Task<DbConnection> DuringAsync(Func<Task> setup, Func<DbCommand, bool> matches)
   {
      var capture = new ConnectionOfADatabaseCommand(matches, fixtureThread: null);
      using var listeners = DiagnosticListener.AllListeners.Subscribe(capture);
      try
      {
         TheCaptureOfThisFlow.Value = capture;
         await setup().caf();
         return capture._connection ?? throw new InvalidOperationException("The fixture did not run its expected database command.");
      }
      finally
      {
         capture._commands?.Dispose();
      }
   }

   bool IsTheFixturesWork() => _fixtureThread is {} fixtureThread ? Environment.CurrentManagedThreadId == fixtureThread : TheCaptureOfThisFlow.Value == this;

   void IObserver<DiagnosticListener>.OnNext(DiagnosticListener listener)
   {
      if(listener.Name == "Compze.Sql.Specifications")
         _commands = listener.Subscribe(this, eventName => eventName == "CommandTextAssigned");
   }

   void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> entry)
   {
      if(IsTheFixturesWork() && entry.Value is DbCommand command && _matches(command))
         _connection = command.Connection;
   }

   public void OnCompleted() {}
   public void OnError(Exception error) => throw new InvalidOperationException("Observing the fixture's database command failed.", error);
}
