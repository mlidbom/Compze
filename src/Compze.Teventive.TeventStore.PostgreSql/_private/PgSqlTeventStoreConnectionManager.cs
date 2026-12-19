using System.Transactions;
using Compze.Internals.Sql.Common.Connections;
using Compze.Threading.Tasks;
using Compze.Internals.Sql.PostgreSql.Connections;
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

   ///<summary>Reads the rows of the query that <paramref name="prepare"/> sets up, in the ambient transaction: see<br/>
   /// <see cref="IDbConnectionPool{TConnection,TCommand,TReader}.ReadRows{TRow}"/>.</summary>
   public IReadOnlyList<TRow> ReadRows<TRow>([InstantHandle] Action<NpgsqlCommand> prepare, [InstantHandle] Func<NpgsqlDataReader, TRow> selectRow) => ReadRows(false, prepare, selectRow);

   ///<summary>Reads the rows of the query that <paramref name="prepare"/> sets up: see<br/>
   /// <see cref="IDbConnectionPool{TConnection,TCommand,TReader}.ReadRows{TRow}"/>.</summary>
   public IReadOnlyList<TRow> ReadRows<TRow>(bool suppressTransactionWarning, [InstantHandle] Action<NpgsqlCommand> prepare, [InstantHandle] Func<NpgsqlDataReader, TRow> selectRow)
   {
      AssertTransactionPolicy(suppressTransactionWarning);
      return _connectionPool.ReadRows(prepare, selectRow);
   }

   ///<summary>Reads the rows of the query that <paramref name="prepare"/> sets up, in the ambient transaction, interrupting the query once<br/>
   /// <paramref name="cancellationToken"/> is cancelled, which then throws an <see cref="OperationCanceledException"/>.</summary>
   public IReadOnlyList<TRow> ReadRows<TRow>([InstantHandle] Action<NpgsqlCommand> prepare, [InstantHandle] Func<NpgsqlDataReader, TRow> selectRow, CancellationToken cancellationToken)
   {
      AssertTransactionPolicy(false);
      return _connectionPool.ReadRows(prepare, selectRow, cancellationToken);
   }

   ///<summary>As <see cref="ReadRows{TRow}(Action{NpgsqlCommand},Func{NpgsqlDataReader,TRow},CancellationToken)"/>, for a caller that awaits it.</summary>
   public async Task<IReadOnlyList<TRow>> ReadRowsAsync<TRow>([InstantHandle] Func<NpgsqlCommand, Task> prepareAsync, [InstantHandle] Func<NpgsqlDataReader, TRow> selectRow, CancellationToken cancellationToken)
   {
      AssertTransactionPolicy(false);
      return await _connectionPool.ReadRowsAsync(prepareAsync, selectRow, cancellationToken).caf();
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