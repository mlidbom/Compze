using System.Data.Common;

namespace Compze.DbPool.Service.InternalSpecifications;

///<summary>A transaction left open on a connection of its own, holding its locks, until it is disposed: that rolls it back and closes the<br/>
/// connection. Disposing it again does nothing.</summary>
sealed class OpenTransaction : IAsyncDisposable
{
   readonly DbConnection _connection;
   readonly DbTransaction _transaction;
   bool _disposed;

   internal OpenTransaction(DbConnection connection, DbTransaction transaction)
   {
      _connection = connection;
      _transaction = transaction;
   }

   public async ValueTask DisposeAsync()
   {
      if(_disposed) return;
      _disposed = true;
      await _transaction.RollbackAsync();
      await _transaction.DisposeAsync();
      await _connection.DisposeAsync();
   }
}
