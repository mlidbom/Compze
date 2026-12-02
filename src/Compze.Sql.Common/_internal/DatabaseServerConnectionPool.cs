using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading;

namespace Compze.Sql.Common._internal;

///<summary>A container's access to the driver pools on one server database. Containers using the same connection string share
/// the driver's physical connections and <see cref="DbConnectionPool{TConnection,TCommand}"/>'s transaction-specific connections.</summary>
abstract class DatabaseServerConnectionPool<TConnection, TCommand> : IDbConnectionPool<TConnection, TCommand>, IDisposable
   where TConnection : IPoolableConnection, ICompzeDbConnection<TCommand>
   where TCommand : DbCommand
{
   readonly LazyCE<string> _connectionString;
   readonly LazyCE<IDbConnectionPool<TConnection, TCommand>> _pool;
   bool _disposed;

   protected DatabaseServerConnectionPool(Func<string> getConnectionString, Func<string, TConnection> createConnection)
   {
      _connectionString = new(getConnectionString);
      _pool = new(() => DbConnectionPool<TConnection, TCommand>.ForConnectionString(ConnectionString, createConnection));
   }

   public string ConnectionString
   {
      get
      {
         State.NotDisposed(_disposed, this);
         return _connectionString.Value;
      }
   }

   public TResult UseConnection<TResult>(Func<TConnection, TResult> func)
   {
      State.NotDisposed(_disposed, this);
      return _pool.Value.UseConnection(func);
   }

   public virtual async Task<TResult> UseConnectionAsync<TResult>(Func<TConnection, Task<TResult>> func, CancellationToken cancellationToken)
   {
      State.NotDisposed(_disposed, this);
      return await _pool.Value.UseConnectionAsync(func, cancellationToken).caf();
   }

   ///<summary>Closes idle connections in the database's pool and its <see cref="PoolsOfTheirOwn"/>. Each driver discards
   /// a checked-out connection when its borrower returns it.</summary>
   public void ClearPools()
   {
      foreach(var connectionString in PoolsOfTheirOwn.ConnectionStringsOfEveryPoolOn(ConnectionString))
         ClearDriverPool(connectionString);
   }

   protected abstract void ClearDriverPool(string connectionString);

   public void Dispose()
   {
      if(_disposed) return;
      //Resolving the string can reserve a test database. A container that never used its database has nothing to clear.
      if(_connectionString.IsInitialized) ClearPools();
      _disposed = true;
   }

   public override string ToString() => _pool.ValueIfInitialized()?.ToString() ?? "Not initialized";
}
