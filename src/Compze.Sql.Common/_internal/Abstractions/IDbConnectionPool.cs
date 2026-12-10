using Compze.Threading.Tasks;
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

   private TResult ExecuteCommand<TResult>(string commandText, Func<TCommand, TResult> execute, CancellationToken cancellationToken) =>
      UseCommand(command =>
      {
#pragma warning disable CA2100 //review: Where Compze's sql layers run SQL with a cancellation token. Compze's sql layers build their SQL from schema constants, integers they format and names asserted to be identifiers: every value is a parameter.
         command.CommandText = commandText;
#pragma warning restore CA2100
         return execute(command);
      }, cancellationToken);

   ///<summary>As <see cref="UseCommand{TResult}(Func{TCommand,TResult})"/>, interrupting the command that <paramref name="action"/> executes<br/>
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
         try
         {
            return action(command);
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
      await UseConnectionAsync(async connection => await connection.UseCommandAsync(action).caf(), cancellationToken).caf();
}
