using System.Transactions;
using Compze.Internals.Sql.Common.Connections;
using Compze.Threading.Tasks;
using Compze.Internals.Sql.MicrosoftSql.Connections;
using JetBrains.Annotations;
using Microsoft.Data.SqlClient;

namespace Compze.Teventive.TeventStore.MicrosoftSql._private;

class MsSqlTeventStoreConnectionManager(IMsSqlConnectionPool sqlConnectionPool)
{
   readonly IMsSqlConnectionPool _connectionPool = sqlConnectionPool;

   public void UseConnection([InstantHandle] Action<ICompzeMsSqlConnection> action)
   {
      AssertTransactionPolicy(false);
      _connectionPool.UseConnection(action);
   }

   public void UseCommand([InstantHandle]Action<SqlCommand> action) => UseCommand(false, action);

   void UseCommand(bool suppressTransactionWarning, [InstantHandle] Action<SqlCommand> action)
   {
      AssertTransactionPolicy(suppressTransactionWarning);
      _connectionPool.UseCommand(action);
   }

   public TResult UseCommand<TResult>(bool suppressTransactionWarning, [InstantHandle] Func<SqlCommand, TResult> action)
   {
      AssertTransactionPolicy(suppressTransactionWarning);
      return _connectionPool.UseCommand(action);
   }

   public async Task<TResult> UseCommandAsync<TResult>(bool suppressTransactionWarning, [InstantHandle] Func<SqlCommand, Task<TResult>> action)
   {
      AssertTransactionPolicy(suppressTransactionWarning);
      return await _connectionPool.UseCommandAsync(action).caf();
   }

   ///<summary>Runs <paramref name="action"/> with a command in the ambient transaction, interrupting the command it executes once<br/>
   /// <paramref name="cancellationToken"/> is cancelled, which then throws an <see cref="OperationCanceledException"/>.</summary>
   public TResult UseCommand<TResult>([InstantHandle] Func<SqlCommand, TResult> action, CancellationToken cancellationToken)
   {
      AssertTransactionPolicy(false);
      return _connectionPool.UseCommand(action, cancellationToken);
   }

   ///<summary>As <see cref="UseCommand{TResult}(Func{SqlCommand,TResult},CancellationToken)"/>, for an <paramref name="action"/> that executes<br/>
   /// its command asynchronously, passing it <paramref name="cancellationToken"/>.</summary>
   public async Task<TResult> UseCommandAsync<TResult>([InstantHandle] Func<SqlCommand, Task<TResult>> action, CancellationToken cancellationToken)
   {
      AssertTransactionPolicy(false);
      return await _connectionPool.UseCommandAsync(action, cancellationToken).caf();
   }

   ///<summary>Returns what <paramref name="read"/> reads of the result of the query that <paramref name="prepare"/> sets up, in the ambient<br/>
   /// transaction: see <see cref="IDbConnectionPool{TConnection,TCommand,TReader}.UseReader{TResult}"/>.</summary>
   public TResult UseReader<TResult>([InstantHandle] Action<SqlCommand> prepare, [InstantHandle] Func<SqlDataReader, TResult> read)
   {
      AssertTransactionPolicy(false);
      return _connectionPool.UseReader(prepare, read);
   }

   ///<summary>Reads the rows of the query that <paramref name="prepare"/> sets up: see<br/>
   /// <see cref="IDbConnectionPool{TConnection,TCommand,TReader}.ReadRows{TRow}"/>.</summary>
   public IReadOnlyList<TRow> ReadRows<TRow>(bool suppressTransactionWarning, [InstantHandle] Action<SqlCommand> prepare, [InstantHandle] Func<SqlDataReader, TRow> selectRow)
   {
      AssertTransactionPolicy(suppressTransactionWarning);
      return _connectionPool.ReadRows(prepare, selectRow);
   }

   ///<summary>Reads the rows of the query that <paramref name="prepare"/> sets up, in the ambient transaction, interrupting the query once<br/>
   /// <paramref name="cancellationToken"/> is cancelled, which then throws an <see cref="OperationCanceledException"/>.</summary>
   public IReadOnlyList<TRow> ReadRows<TRow>([InstantHandle] Action<SqlCommand> prepare, [InstantHandle] Func<SqlDataReader, TRow> selectRow, CancellationToken cancellationToken)
   {
      AssertTransactionPolicy(false);
      return _connectionPool.ReadRows(prepare, selectRow, cancellationToken);
   }

   ///<summary>As <see cref="ReadRows{TRow}(Action{SqlCommand},Func{SqlDataReader,TRow},CancellationToken)"/>, for a caller that awaits it.</summary>
   public async Task<IReadOnlyList<TRow>> ReadRowsAsync<TRow>([InstantHandle] Action<SqlCommand> prepare, [InstantHandle] Func<SqlDataReader, TRow> selectRow, CancellationToken cancellationToken)
   {
      AssertTransactionPolicy(false);
      return await _connectionPool.ReadRowsAsync(prepare, selectRow, cancellationToken).caf();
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
