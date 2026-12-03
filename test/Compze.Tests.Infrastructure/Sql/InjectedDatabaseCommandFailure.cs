using System.Data.Common;
using System.Diagnostics;
using Compze.Internals.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using MySqlConnector;
using Npgsql;

namespace Compze.Tests.Infrastructure.Sql;

///<summary>Fails the next command on one database whose SQL text matches, as a database fails a command naming a table it<br/>
/// doesn't have: an error no retry can heal. Lets a specification see what the code it specifies does when its database<br/>
/// fails, on every SQL layer: it replaces the command's text as Compze's SQL layers report assigning it.</summary>
///<remarks>Fails one command only. Disposing it before then fails none.</remarks>
public sealed class InjectedDatabaseCommandFailure : IDisposable, IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
   ///<summary>The table the failed command reads, which no database has: the error the database answers with names it.</summary>
   public const string MissingTable = "compze_specification_injected_failure";

   readonly DatabaseIdentity _identity;
   readonly string _database;
   readonly Func<string, bool> _matches;
   readonly TaskCompletionSource<string> _injected = new(TaskCreationOptions.RunContinuationsAsynchronously);
   readonly IDisposable _listeners;
   IDisposable? _commands;

   InjectedDatabaseCommandFailure(string connectionString, Func<string, bool> matches)
   {
      _identity = DatabaseIdentity.OfTheCurrentSqlLayer();
      _database = _identity.DatabaseNamedIn(connectionString);
      _matches = matches;
      _listeners = DiagnosticListener.AllListeners.Subscribe(this);
   }

   ///<summary>Fails the first command on the database <paramref name="connectionString"/> names whose SQL text<br/>
   /// <paramref name="matches"/>.</summary>
   public static InjectedDatabaseCommandFailure OfTheNextCommand(string connectionString, Func<string, bool> matches) => new(connectionString, matches);

   ///<summary>Completes with the SQL text the failed command had, once it has been replaced.</summary>
   public Task<string> Injected => _injected.Task;

   ///<summary>Tells the database a connection of the current SQL layer is to. Other specifications, of other SQL layers, run<br/>
   /// in the same process at the same time, so a connection of another provider is never this one's database.</summary>
   sealed class DatabaseIdentity(Type connectionType, Func<string, string> databaseNamedIn)
   {
      readonly Type _connectionType = connectionType;
      internal Func<string, string> DatabaseNamedIn { get; } = databaseNamedIn;

      internal bool IsTheDatabaseOf(DbConnection connection, string database) =>
         connection.GetType() == _connectionType && DatabaseNamedIn(connection.ConnectionString) == database;

      internal static DatabaseIdentity OfTheCurrentSqlLayer() => TestEnv.SqlLayer switch
      {
         SqlLayer.Sqlite or SqlLayer.SqliteMemory => new(typeof(SqliteConnection), connectionString => new SqliteConnectionStringBuilder(connectionString).DataSource),
         SqlLayer.MsSql => new(typeof(SqlConnection), connectionString => new SqlConnectionStringBuilder(connectionString).InitialCatalog),
         SqlLayer.PgSql => new(typeof(NpgsqlConnection), connectionString => new NpgsqlConnectionStringBuilder(connectionString).Database ?? ""),
         SqlLayer.MySql => new(typeof(MySqlConnection), connectionString => new MySqlConnectionStringBuilder(connectionString).Database),
         var unknown => throw new InvalidOperationException($"No database identity for {unknown}.")
      };
   }

   void IObserver<DiagnosticListener>.OnNext(DiagnosticListener listener)
   {
      if(listener.Name == "Compze.Sql.Specifications")
         _commands = listener.Subscribe(this, eventName => eventName == "CommandTextAssigned");
   }

   void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> entry)
   {
      if(_injected.Task.IsCompleted || entry.Value is not DbCommand { Connection: {} connection } command) return;
      if(!_identity.IsTheDatabaseOf(connection, _database) || !_matches(command.CommandText)) return;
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
