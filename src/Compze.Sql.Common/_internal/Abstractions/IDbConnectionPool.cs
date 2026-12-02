using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.SystemCE;

namespace Compze.Sql.Common._internal.Abstractions;

interface IDbConnectionPool<out TConnection, out TCommand>
   where TConnection : IPoolableConnection, ICompzeDbConnection<TCommand>
   where TCommand : DbCommand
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

   private TResult ExecuteCommand<TResult>(string commandText, Func<TCommand, TResult> execute, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      return UseCommand(command =>
      {
         //The driver's synchronous open is bounded by its connect timeout. Check again once it has returned.
         command.CommandText = commandText;
         using var registration = cancellationToken.Register(command.Cancel);
         cancellationToken.ThrowIfCancellationRequested();
         try
         {
            return execute(command);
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
      });
   }

   async Task<int> ExecuteNonQueryAsync(string commandText) =>
      await UseConnectionAsync(async connection => await connection.ExecuteNonQueryAsync(commandText).caf()).caf();

   void UseCommand(Action<TCommand> action) =>
      UseConnection(connection => connection.UseCommand(action));

   TResult UseCommand<TResult>(Func<TCommand, TResult> action) =>
      UseConnection(connection => connection.UseCommand(action));

   async Task<TResult> UseCommandAsync<TResult>(Func<TCommand, Task<TResult>> action, CancellationToken cancellationToken = default) =>
      await UseConnectionAsync(async connection => await connection.UseCommandAsync(action, cancellationToken).caf(), cancellationToken).caf();
}
