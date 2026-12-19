using System.Diagnostics;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._private;
using Compze.Sql.Common.Commands;
using Compze.Threading.Tasks;

namespace Compze.Sql.Common.Connections;

///<summary>A connection to a database through a driver whose commands are <typeparamref name="TCommand"/>s and whose readers of a query's<br/>
/// result are <typeparamref name="TReader"/>s. It runs statements with <see cref="UseCommand(Action{TCommand})"/> and its siblings, and<br/>
/// queries whose result it reads with <see cref="UseReader{TResult}"/> and its siblings: a read is an operation of its own.</summary>
public interface ICompzeDbConnection<out TCommand, out TReader>
   where TCommand : DbCommand
   where TReader : DbDataReader
{
   TCommand CreateCommand();

   ///<summary>Runs the statements that <paramref name="action"/> executes on a new command. When they take long, the log says so:<br/>
   /// see <see cref="LongDatabaseWaits"/>.</summary>
   void UseCommand(Action<TCommand> action)
   {
      using var command = CreateCommand();
      var startedAt = Stopwatch.GetTimestamp();
      action(command);
      LongDatabaseWaits.SayIfTheStatementTookLong(startedAt, command);
   }

   ///<summary>Runs the statements that <paramref name="action"/> executes on a new command, and returns what it returns. When they take<br/>
   /// long, the log says so: see <see cref="LongDatabaseWaits"/>.</summary>
   TResult UseCommand<TResult>(Func<TCommand, TResult> action)
   {
      using var command = CreateCommand();
      var startedAt = Stopwatch.GetTimestamp();
      var result = action(command);
      LongDatabaseWaits.SayIfTheStatementTookLong(startedAt, command);
      return result;
   }

   ///<summary><see cref="ICompzeDbConnection{TCommand,TReader}.UseCommand{TResult}(Func{TCommand,TResult})"/>, for a caller that awaits it.</summary>
   async Task<TResult> UseCommandAsync<TResult>(Func<TCommand, Task<TResult>> action)
   {
      var command = CreateCommand();
      //makes sure DisposeAsync is called without capturing sync context. We can't do it inline because then command would be ConfiguredAsyncDisposable, not TCommand
      await using var _ = command.caf();
      var startedAt = Stopwatch.GetTimestamp();
      var result = await action(command).caf();
      LongDatabaseWaits.SayIfTheStatementTookLong(startedAt, command);
      return result;
   }

   ///<summary>Executes the query that <paramref name="prepare"/> sets up on a new command, and returns what <paramref name="read"/> reads of<br/>
   /// its result. When the query takes long until its result begins to arrive, the log says so: see <see cref="LongDatabaseWaits"/>. A<br/>
   /// <paramref name="cancellationToken"/> that is cancelled interrupts the query and the read with <see cref="DbCommand.Cancel"/>, which the<br/>
   /// driver reports as it does.</summary>
   ///<remarks>The one place Compze executes a reader, which a code policy holds its libraries to: so that a query is timed until its result<br/>
   /// begins to arrive, apart from however long its caller takes to read it, such as a memory image reloading every row.</remarks>
   TResult UseReader<TResult>(Action<TCommand> prepare, Func<TReader, TResult> read, CancellationToken cancellationToken = default)
   {
      using var command = CreateCommand();
      using var interruptTheQuery = cancellationToken.CanBeCanceled ? cancellationToken.Register(command.Cancel) : default;
      var startedAt = Stopwatch.GetTimestamp();
      prepare(command);
      cancellationToken.ThrowIfCancellationRequested();
      using var reader = (TReader)command.ExecuteReader();
      LongDatabaseWaits.SayIfTheQueryTookLong(startedAt, command);
      return read(reader);
   }

   ///<summary><see cref="UseReader{TResult}"/>, for a <paramref name="read"/> that returns nothing, such as one that hands on each row as it<br/>
   /// reads it.</summary>
   void UseReader(Action<TCommand> prepare, Action<TReader> read, CancellationToken cancellationToken = default) =>
      UseReader(prepare, read.ToFunc(), cancellationToken);

   ///<summary><see cref="UseReader{TResult}"/>, for a caller that awaits it, whose <paramref name="prepareAsync"/> may await, such as to prepare<br/>
   /// the statement on the server: see <see cref="DbCommandBX.PrepareStatementAsync"/>.</summary>
   async Task<TResult> UseReaderAsync<TResult>(Func<TCommand, Task> prepareAsync, Func<TReader, Task<TResult>> read, CancellationToken cancellationToken = default)
   {
      var command = CreateCommand();
      await using var _ = command.caf();
      var startedAt = Stopwatch.GetTimestamp();
      await prepareAsync(command).caf();
      var reader = (TReader)await command.ExecuteReaderAsync(cancellationToken).caf();
      await using var __ = reader.caf();
      LongDatabaseWaits.SayIfTheQueryTookLong(startedAt, command);
      return await read(reader).caf();
   }

   ///<summary><see cref="UseReader{TResult}"/>, for a caller that awaits it.</summary>
   Task<TResult> UseReaderAsync<TResult>(Action<TCommand> prepare, Func<TReader, Task<TResult>> read, CancellationToken cancellationToken = default) =>
      UseReaderAsync(command =>
      {
         prepare(command);
         return Task.CompletedTask;
      }, read, cancellationToken);

   ///<summary>Executes the query that <paramref name="prepare"/> sets up on a new command, and returns what <paramref name="selectRow"/><br/>
   /// selects of each row of its result, in the order the rows came: see <see cref="UseReader{TResult}"/>.</summary>
   IReadOnlyList<TRow> ReadRows<TRow>(Action<TCommand> prepare, Func<TReader, TRow> selectRow, CancellationToken cancellationToken = default) =>
      UseReader(prepare, reader => reader.SelectEachRow(selectRow), cancellationToken);

   ///<summary><see cref="ReadRows{TRow}"/>, for a caller that awaits it.</summary>
   Task<IReadOnlyList<TRow>> ReadRowsAsync<TRow>(Action<TCommand> prepare, Func<TReader, TRow> selectRow, CancellationToken cancellationToken = default) =>
      ReadRowsAsync(command =>
      {
         prepare(command);
         return Task.CompletedTask;
      }, selectRow, cancellationToken);

   ///<summary><see cref="ReadRows{TRow}"/>, for a caller that awaits it, whose <paramref name="prepareAsync"/> may await: see<br/>
   /// <see cref="ICompzeDbConnection{TCommand,TReader}.UseReaderAsync{TResult}(Func{TCommand,Task},Func{TReader,Task{TResult}},CancellationToken)"/>.</summary>
   Task<IReadOnlyList<TRow>> ReadRowsAsync<TRow>(Func<TCommand, Task> prepareAsync, Func<TReader, TRow> selectRow, CancellationToken cancellationToken = default) =>
      UseReaderAsync(prepareAsync, reader => reader.SelectEachRowAsync(selectRow, cancellationToken), cancellationToken);

   int ExecuteNonQuery(string commandText) => UseCommand(command => command.ExecuteNonQuery(commandText));

   async Task<int> ExecuteNonQueryAsync(string commandText) => await UseCommandAsync(async command => await command.ExecuteNonQueryAsync(commandText).caf()).caf();

   object? ExecuteScalar(string commandText) => UseCommand(command => command.ExecuteScalar(commandText));

   async Task<object?> ExecuteScalarAsync(string commandText) => await UseCommandAsync(async command => await command.SetCommandText(commandText).ExecuteScalarAsync().caf()).caf();
}
