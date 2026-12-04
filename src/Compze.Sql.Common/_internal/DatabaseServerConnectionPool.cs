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
   readonly ConnectionStringSource _connectionStringSource;
   readonly LazyCE<IDbConnectionPool<TConnection, TCommand>> _pool;

   ///<summary>The connection string, once the first synchronous or asynchronous use has got it from <see cref="_connectionStringSource"/>.<br/>
   /// Two first uses at once may both get it: the source gives the same string each time.</summary>
   volatile string? _connectionString;
   bool _disposed;

   protected DatabaseServerConnectionPool(ConnectionStringSource connectionStringSource, Func<string, TConnection> createConnection)
   {
      _connectionStringSource = connectionStringSource;
      _pool = new(() => DbConnectionPool<TConnection, TCommand>.ForConnectionString(ConnectionString, createConnection));
   }

   ///<summary>Where its database comes from, which decides what disposing it does: see <see cref="ServerDatabaseOrigin"/>.</summary>
   public ServerDatabaseOrigin Origin => _connectionStringSource.Origin;

   public string ConnectionString
   {
      get
      {
         State.NotDisposed(_disposed, this);
         return _connectionString ??= _connectionStringSource.Get();
      }
   }

   ///<summary><see cref="ConnectionString"/>, awaiting the source: the first asynchronous use waits for a test database pool's reservation<br/>
   /// without holding a thread.</summary>
   public async Task<string> ConnectionStringAsync(CancellationToken cancellationToken)
   {
      State.NotDisposed(_disposed, this);
      return _connectionString ??= await _connectionStringSource.GetAsync(cancellationToken).caf();
   }

   public TResult UseConnection<TResult>(Func<TConnection, TResult> func)
   {
      State.NotDisposed(_disposed, this);
      return _pool.Value.UseConnection(func);
   }

   public virtual async Task<TResult> UseConnectionAsync<TResult>(Func<TConnection, Task<TResult>> func, CancellationToken cancellationToken)
   {
      await ConnectionStringAsync(cancellationToken).caf();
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

   ///<summary>Closes this process's idle connections to an application's own database, so that the application can drop it, and leaves<br/>
   /// those to a database a test database pool lent for the pool's next borrower in the process: see <see cref="ServerDatabaseOrigin"/>.</summary>
   public void Dispose()
   {
      if(_disposed) return;
      //Resolving the string can reserve a test database. A container that never used its database has nothing to clear.
      if(Origin == ServerDatabaseOrigin.ApplicationConfiguration && _connectionString != null) ClearPools();
      _disposed = true;
   }

   public override string ToString() => _pool.ValueIfInitialized()?.ToString() ?? "Not initialized";
}
