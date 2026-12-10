using System.Transactions;
using Compze.Threading.Tasks;
using Compze.Sql.PostgreSql._internal;
using JetBrains.Annotations;
using Npgsql;

namespace Compze.Teventive.TeventStore.PostgreSql._private;

class PgSqlTeventStoreConnectionManager(IPgSqlConnectionPool sqlConnectionPool)
{
   readonly IPgSqlConnectionPool _connectionPool = sqlConnectionPool;

   public void UseConnection([InstantHandle] Action<ICompzeNpgsqlConnection> action)
   {
      AssertTransactionPolicy(false);
      _connectionPool.UseConnection(action);
   }

   public void UseCommand([InstantHandle]Action<NpgsqlCommand> action) => UseCommand(false, action);

   void UseCommand(bool suppressTransactionWarning, [InstantHandle] Action<NpgsqlCommand> action)
   {
      AssertTransactionPolicy(suppressTransactionWarning);
      _connectionPool.UseCommand(action);
   }

   public TResult UseCommand<TResult>([InstantHandle]Func<NpgsqlCommand, TResult> action) => UseCommand(false, action);
   public TResult UseCommand<TResult>(bool suppressTransactionWarning, [InstantHandle] Func<NpgsqlCommand, TResult> action)
   {
      AssertTransactionPolicy(suppressTransactionWarning);
      return _connectionPool.UseCommand(action);
   }

   public async Task<TResult> UseCommandAsync<TResult>(bool suppressTransactionWarning, [InstantHandle] Func<NpgsqlCommand, Task<TResult>> action)
   {
      AssertTransactionPolicy(suppressTransactionWarning);
      return await _connectionPool.UseCommandAsync(action).caf();
   }

   ///<summary>Runs <paramref name="action"/> with a command in the ambient transaction, interrupting the command it executes once<br/>
   /// <paramref name="cancellationToken"/> is cancelled, which then throws an <see cref="OperationCanceledException"/>.</summary>
   public TResult UseCommand<TResult>([InstantHandle] Func<NpgsqlCommand, TResult> action, CancellationToken cancellationToken)
   {
      AssertTransactionPolicy(false);
      return _connectionPool.UseCommand(action, cancellationToken);
   }

   ///<summary>As <see cref="UseCommand{TResult}(Func{NpgsqlCommand,TResult},CancellationToken)"/>, for an <paramref name="action"/> that executes<br/>
   /// its command asynchronously, passing it <paramref name="cancellationToken"/>.</summary>
   public async Task<TResult> UseCommandAsync<TResult>([InstantHandle] Func<NpgsqlCommand, Task<TResult>> action, CancellationToken cancellationToken)
   {
      AssertTransactionPolicy(false);
      return await _connectionPool.UseCommandAsync(action, cancellationToken).caf();
   }

   // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
   static void AssertTransactionPolicy(bool suppressTransactionWarning)
   {
      if (!suppressTransactionWarning && Transaction.Current == null)
      {
         throw new Exception("You must use a transaction to make modifications to the tevent store.");
      }
   }
}