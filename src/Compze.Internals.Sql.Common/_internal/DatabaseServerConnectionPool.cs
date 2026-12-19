using Compze.Contracts;
using Compze.Internals.Sql.Common._private;
using Compze.Internals.Sql.Common.Connections;

namespace Compze.Internals.Sql.Common._internal;

///<summary>A container's access to the driver pools on one server database, whose connections its <see cref="ConnectionSource"/> opens.<br/>
/// Containers using the same source share the driver's physical connections and <see cref="DbConnectionPool{TConnection,TCommand,TReader}"/>'s<br/>
/// transaction-specific connections.</summary>
abstract class DatabaseServerConnectionPool<TConnection, TCommand, TReader> : IDbConnectionPool<TConnection, TCommand, TReader>, IDisposable
   where TConnection : IPoolableConnection, ICompzeDbConnection<TCommand, TReader>
   where TCommand : DbCommand
   where TReader : DbDataReader
{
   readonly ConnectionSource _connectionSource;
   readonly IDbConnectionPool<TConnection, TCommand, TReader> _pool;
   bool _disposed;

   ///<summary>The pool of <paramref name="connectionSource"/>'s connections, each a <typeparamref name="TConnection"/> that<br/>
   /// <paramref name="newConnection"/> makes, which opens through the source.</summary>
   protected DatabaseServerConnectionPool(ConnectionSource connectionSource, Func<TConnection> newConnection)
   {
      _connectionSource = connectionSource;
      _pool = DbConnectionPool<TConnection, TCommand, TReader>.Of(connectionSource, newConnection);
   }

   public TResult UseConnection<TResult>(Func<TConnection, TResult> func)
   {
      State.NotDisposed(_disposed, this);
      return _pool.UseConnection(func);
   }

   public virtual Task<TResult> UseConnectionAsync<TResult>(Func<TConnection, Task<TResult>> func, CancellationToken cancellationToken)
   {
      State.NotDisposed(_disposed, this);
      return _pool.UseConnectionAsync(func, cancellationToken);
   }

   ///<summary>Lets go of this process's idle connections to an application's own database, so that the application can drop it, and leaves<br/>
   /// those to a database a test database pool lent to the pool: see <see cref="ConnectionSource.LetGoOfIdleConnections"/>.</summary>
   public void Dispose()
   {
      if(_disposed) return;
      _connectionSource.LetGoOfIdleConnections();
      _disposed = true;
   }

   public override string ToString() => _pool.ToString() ?? "";
}
