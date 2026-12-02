using System.Diagnostics;
using System.Transactions;
using Compze.Sql.Sqlite._internal;
using Compze.Sql.Common._internal;
using Microsoft.Data.Sqlite;
using SQLitePCL;
using IsolationLevel = System.Data.IsolationLevel;

namespace Compze.Sql.Sqlite._private;

///<summary>The transaction a SQLite connection begins in its database to take part in an ambient transaction, as that transaction's<br/>
/// decision (<see cref="DatabaseTransactionAsTheDecision"/>), and the database's <see cref="SqliteWriteGate"/>, which it holds from<br/>
/// before it begins until it ends.</summary>
///<remarks>It begins with BEGIN IMMEDIATE, which Microsoft.Data.Sqlite issues for read committed, so it holds the database's write lock<br/>
/// from its start, across processes too. A commit that fails leaves it uncommitted: SQLite runs in the process, so no connection can<br/>
/// break between the commit and its answer.</remarks>
sealed class SqliteTransactionAsTheDecision : DatabaseTransactionAsTheDecision
{
   readonly SqliteWriteGate _writeGate;
   readonly SqliteConnection _connection;

   SqliteTransactionAsTheDecision(SqliteConnection connection, SqliteTransaction databaseTransaction, Transaction ambientTransaction, SqliteWriteGate writeGate)
      : base(databaseTransaction, ambientTransaction, "a SQLite connection")
   {
      _connection = connection;
      _writeGate = writeGate;
      TakePartInTheAmbientTransaction();
   }

   ///<summary>Takes <paramref name="writeGate"/>, begins a transaction on <paramref name="connection"/>, and has it take part in<br/>
   /// <paramref name="ambientTransaction"/> as its decision.</summary>
   internal static SqliteTransactionAsTheDecision Begin(SqliteConnection connection, SqliteWriteGate writeGate, Transaction ambientTransaction)
   {
      writeGate.Take();
      return BeginWithTheGateTaken(connection, writeGate, ambientTransaction, CancellationToken.None);
   }

   ///<summary>As <see cref="Begin"/>, once the caller has taken <paramref name="writeGate"/>, such as with <see cref="SqliteWriteGate.TakeAsync"/>:<br/>
   /// the transaction releases the gate as it ends, or now, if it fails to begin.</summary>
   internal static SqliteTransactionAsTheDecision BeginWithTheGateTaken(SqliteConnection connection, SqliteWriteGate writeGate, Transaction ambientTransaction, CancellationToken cancellationToken)
   {
      SqliteTransaction databaseTransaction;
      try
      {
         databaseTransaction = cancellationToken.CanBeCanceled
                                  ? BeginWhileWaitingForOtherWriters(connection, cancellationToken)
                                  : connection.BeginTransaction(IsolationLevel.ReadCommitted);
      }
      catch
      {
         writeGate.Release();
         throw;
      }

      return new SqliteTransactionAsTheDecision(connection, databaseTransaction, ambientTransaction, writeGate);
   }

   ///<summary>Waits for a writer outside <see cref="SqliteWriteGate"/>, such as another process. Microsoft.Data.Sqlite retries
   /// a busy BEGIN IMMEDIATE synchronously until its command timeout, in whole seconds. Give it one second at a time
   /// to check cancellation between attempts, within the connection's original timeout. A busy BEGIN began no transaction.</summary>
   static SqliteTransaction BeginWhileWaitingForOtherWriters(SqliteConnection connection, CancellationToken cancellationToken)
   {
      var configuredTimeout = connection.DefaultTimeout;
      var started = Stopwatch.GetTimestamp();
      //Let the provider retry SQLITE_BUSY itself. A five-second native busy handler would outlast the one-second command timeout.
      SqliteException.ThrowExceptionForRC(raw.sqlite3_busy_timeout(connection.Handle, 0), connection.Handle);
      connection.DefaultTimeout = 1;
      try
      {
         while(true)
         {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
               return connection.BeginTransaction(IsolationLevel.ReadCommitted);
            }
            catch(SqliteException conflict) when(SqlExceptions.Sqlite.IsTransientLockConflict(conflict))
            {
               cancellationToken.ThrowIfCancellationRequested();
               if(configuredTimeout != 0 && Stopwatch.GetElapsedTime(started).TotalSeconds >= configuredTimeout) throw;
            }
         }
      }
      finally
      {
         connection.DefaultTimeout = configuredTimeout;
         SqliteException.ThrowExceptionForRC(raw.sqlite3_busy_timeout(connection.Handle, ICompzeSqliteConnection.CompzeSqliteConnection.BusyTimeoutMilliseconds), connection.Handle);
      }
   }

   protected override bool CertainlyDidNotCommitAfter(Exception commitFailure) => true;

   ///<remarks>When SQLite turns a commit into a rollback itself, as it does when a commit hook refuses the commit, Microsoft.Data.Sqlite<br/>
   /// may not notice: disposing its transaction then runs a ROLLBACK, which fails, finding no transaction, and completes the transaction<br/>
   /// as it fails. SQLite has no transaction when the connection is back in autocommit mode.</remarks>
   protected override bool TheDatabaseHadRolledBackItselfWhen(Exception rollbackFailure) =>
      rollbackFailure is SqliteException && raw.sqlite3_get_autocommit(_connection.Handle) != 0;

   protected override void OnEnded() => _writeGate.Release();
}
