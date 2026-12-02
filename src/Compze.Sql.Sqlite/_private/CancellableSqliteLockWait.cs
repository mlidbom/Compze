using System.Diagnostics;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace Compze.Sql.Sqlite._private;

///<summary>Lets a repeatable SQLite operation check cancellation between Microsoft.Data.Sqlite's synchronous lock waits.
/// A read may be repeated, as may a BEGIN IMMEDIATE that failed to take the writer lock.</summary>
sealed class CancellableSqliteLockWait : IDisposable
{
   internal const int ConfiguredBusyTimeoutMilliseconds = 5000;
   readonly SqliteConnection _connection;
   readonly CancellationToken _cancellationToken;
   readonly int _originalTimeout;
   readonly long _started = Stopwatch.GetTimestamp();

   internal CancellableSqliteLockWait(SqliteConnection connection, CancellationToken cancellationToken)
   {
      _connection = connection;
      _cancellationToken = cancellationToken;
      _originalTimeout = connection.DefaultTimeout;
      //The driver retries busy/locked in managed code. A five-second native busy handler would outlast the one-second command timeout.
      SetBusyTimeout(0);
      connection.DefaultTimeout = 1;
   }

   internal bool MayRetry()
   {
      _cancellationToken.ThrowIfCancellationRequested();
      return _originalTimeout == 0 || Stopwatch.GetElapsedTime(_started).TotalSeconds < _originalTimeout;
   }

   public void Dispose()
   {
      _connection.DefaultTimeout = _originalTimeout;
      SetBusyTimeout(ConfiguredBusyTimeoutMilliseconds);
   }

   void SetBusyTimeout(int milliseconds) =>
      SqliteException.ThrowExceptionForRC(raw.sqlite3_busy_timeout(_connection.Handle, milliseconds), _connection.Handle);
}
