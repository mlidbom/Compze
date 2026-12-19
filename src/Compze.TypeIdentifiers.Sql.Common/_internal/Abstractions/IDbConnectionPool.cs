using Compze.Threading.Tasks;

namespace Compze.TypeIdentifiers.Sql.Common._internal.Abstractions;

///<summary>Where Compze's code gets its connections to one database, and runs its statements and queries on them: see<br/>
/// <see cref="ICompzeDbConnection{TCommand,TReader}"/>, whose operations it runs each on a connection of its own, or on its<br/>
/// ambient transaction's.</summary>
interface IDbConnectionPool<out TConnection, out TCommand, out TReader>
   where TConnection : IPoolableConnection, ICompzeDbConnection<TCommand, TReader>
   where TCommand : DbCommand
   where TReader : DbDataReader
{
   TResult UseConnection<TResult>(Func<TConnection, TResult> func);

   void UseConnection(Action<TConnection> action) => UseConnection(action.ToFunc());

   Task<TResult> UseConnectionAsync<TResult>(Func<TConnection, Task<TResult>> func, CancellationToken cancellationToken = default);

   int ExecuteNonQuery(string commandText) =>
      UseConnection(connection => connection.ExecuteNonQuery(commandText));

   object? ExecuteScalar(string commandText) =>
      UseConnection(connection => connection.ExecuteScalar(commandText));

   int ExecuteNonQuery(string commandText, CancellationToken cancellationToken) =>
      ExecuteCommand(commandText, command => command.ExecuteNonQuery(), cancellationToken);

   object? ExecuteScalar(string commandText, CancellationToken cancellationToken) =>
      ExecuteCommand(commandText, command => command.ExecuteScalar(), cancellationToken);

   ///<summary>Whether the driver reports that its executing command was interrupted by <see cref="DbCommand.Cancel"/>.</summary>
   protected bool IsCommandCancellation(DbException failure) => false;

   ///<summary>Whether the driver reports an interrupted command as this particular <see cref="InvalidOperationException"/>.</summary>
   protected bool IsCommandCancellation(InvalidOperationException failure) => false;

   private TResult ExecuteCommand<TResult>(string commandText, Func<TCommand, TResult> execute, CancellationToken cancellationToken) =>
      UseCommand(command =>
      {
#pragma warning disable CA2100 //review: Where Compze's sql layers run SQL with a cancellation token. Compze's sql layers build their SQL from schema constants, integers they format and names asserted to be identifiers: every value is a parameter.
         command.CommandText = commandText;
#pragma warning restore CA2100
         return execute(command);
      }, cancellationToken);

   ///<summary>As <see cref="IDbConnectionPool{TConnection,TCommand,TReader}.UseCommand{TResult}(Func{TCommand,TResult})"/>, interrupting the command that <paramref name="action"/> executes<br/>
   /// once <paramref name="cancellationToken"/> is cancelled, with <see cref="DbCommand.Cancel"/>: it then throws an<br/>
   /// <see cref="OperationCanceledException"/>, whatever the driver reports the interruption as.</summary>
   ///<remarks>A cancellation that reaches the driver before its command is executing may be lost: the command then runs to its end.</remarks>
   TResult UseCommand<TResult>(Func<TCommand, TResult> action, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      return UseCommand(command =>
      {
         using var registration = cancellationToken.Register(command.Cancel);
         //The driver's synchronous open is bounded by its connect timeout. Check again once it has returned.
         cancellationToken.ThrowIfCancellationRequested();
         return ReportingAnInterruptionAsACancellation(() => action(command), cancellationToken);
      });
   }

   ///<summary>Runs <paramref name="run"/>, which executes a command that <paramref name="cancellationToken"/> interrupts with<br/>
   /// <see cref="DbCommand.Cancel"/>, throwing an <see cref="OperationCanceledException"/> for that token once it is cancelled, whatever the<br/>
   /// driver reports the interruption as.</summary>
   private TResult ReportingAnInterruptionAsACancellation<TResult>(Func<TResult> run, CancellationToken cancellationToken)
   {
      try
      {
         return run();
      }
      catch(DbException failure) when(cancellationToken.IsCancellationRequested && IsCommandCancellation(failure))
      {
         throw new OperationCanceledException(failure.Message, failure, cancellationToken);
      }
      catch(InvalidOperationException failure) when(cancellationToken.IsCancellationRequested && IsCommandCancellation(failure))
      {
         throw new OperationCanceledException(failure.Message, failure, cancellationToken);
      }
      catch(OperationCanceledException failure) when(cancellationToken.IsCancellationRequested && failure.CancellationToken != cancellationToken)
      {
         throw new OperationCanceledException(failure.Message, failure, cancellationToken);
      }
   }

   ///<summary><see cref="ICompzeDbConnection{TCommand,TReader}.UseReader{TResult}"/>, on a connection of the pool's. A<br/>
   /// <paramref name="cancellationToken"/> that is cancelled makes it throw an <see cref="OperationCanceledException"/>, whatever the driver<br/>
   /// reports the interrupted query as.</summary>
   TResult UseReader<TResult>(Action<TCommand> prepare, Func<TReader, TResult> read, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      return ReportingAnInterruptionAsACancellation(() => UseConnection(connection => connection.UseReader(prepare, read, cancellationToken)), cancellationToken);
   }

   ///<summary><see cref="UseReader{TResult}"/>, for a <paramref name="read"/> that returns nothing, such as one that hands on each row as it<br/>
   /// reads it.</summary>
   void UseReader(Action<TCommand> prepare, Action<TReader> read, CancellationToken cancellationToken = default) =>
      UseReader(prepare, read.ToFunc(), cancellationToken);

   ///<summary><see cref="ICompzeDbConnection{TCommand,TReader}.UseReaderAsync{TResult}(Func{TCommand,Task},Func{TReader,Task{TResult}},CancellationToken)"/>,<br/>
   /// on a connection of the pool's.</summary>
   async Task<TResult> UseReaderAsync<TResult>(Func<TCommand, Task> prepareAsync, Func<TReader, Task<TResult>> read, CancellationToken cancellationToken = default) =>
      await UseConnectionAsync(async connection => await connection.UseReaderAsync(prepareAsync, read, cancellationToken).caf(), cancellationToken).caf();

   ///<summary><see cref="ICompzeDbConnection{TCommand,TReader}.UseReaderAsync{TResult}(Action{TCommand},Func{TReader,Task{TResult}},CancellationToken)"/>,<br/>
   /// on a connection of the pool's.</summary>
   async Task<TResult> UseReaderAsync<TResult>(Action<TCommand> prepare, Func<TReader, Task<TResult>> read, CancellationToken cancellationToken = default) =>
      await UseConnectionAsync(async connection => await connection.UseReaderAsync(prepare, read, cancellationToken).caf(), cancellationToken).caf();

   ///<summary><see cref="ICompzeDbConnection{TCommand,TReader}.ReadRows{TRow}"/>, on a connection of the pool's: see <see cref="UseReader{TResult}"/>.</summary>
   IReadOnlyList<TRow> ReadRows<TRow>(Action<TCommand> prepare, Func<TReader, TRow> selectRow, CancellationToken cancellationToken = default)
   {
      cancellationToken.ThrowIfCancellationRequested();
      return ReportingAnInterruptionAsACancellation(() => UseConnection(connection => connection.ReadRows(prepare, selectRow, cancellationToken)), cancellationToken);
   }

   ///<summary><see cref="ICompzeDbConnection{TCommand,TReader}.ReadRowsAsync{TRow}(Action{TCommand},Func{TReader,TRow},CancellationToken)"/>,<br/>
   /// on a connection of the pool's.</summary>
   async Task<IReadOnlyList<TRow>> ReadRowsAsync<TRow>(Action<TCommand> prepare, Func<TReader, TRow> selectRow, CancellationToken cancellationToken = default) =>
      await UseConnectionAsync(async connection => await connection.ReadRowsAsync(prepare, selectRow, cancellationToken).caf(), cancellationToken).caf();

   ///<summary><see cref="ICompzeDbConnection{TCommand,TReader}.ReadRowsAsync{TRow}(Func{TCommand,Task},Func{TReader,TRow},CancellationToken)"/>,<br/>
   /// on a connection of the pool's.</summary>
   async Task<IReadOnlyList<TRow>> ReadRowsAsync<TRow>(Func<TCommand, Task> prepareAsync, Func<TReader, TRow> selectRow, CancellationToken cancellationToken = default) =>
      await UseConnectionAsync(async connection => await connection.ReadRowsAsync(prepareAsync, selectRow, cancellationToken).caf(), cancellationToken).caf();

   async Task<int> ExecuteNonQueryAsync(string commandText) =>
      await UseConnectionAsync(async connection => await connection.ExecuteNonQueryAsync(commandText).caf()).caf();

   void UseCommand(Action<TCommand> action) =>
      UseConnection(connection => connection.UseCommand(action));

   TResult UseCommand<TResult>(Func<TCommand, TResult> action) =>
      UseConnection(connection => connection.UseCommand(action));

   async Task<TResult> UseCommandAsync<TResult>(Func<TCommand, Task<TResult>> action, CancellationToken cancellationToken = default) =>
      await UseConnectionAsync(async connection => await connection.UseCommandAsync(action).caf(), cancellationToken).caf();
}
