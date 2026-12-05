using System.Transactions;
using Compze.Sql.Common._internal.Abstractions;
using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Sql.Sqlite._private;
using Microsoft.Data.Sqlite;

namespace Compze.Sql.Sqlite._internal;

interface ICompzeSqliteConnection : IPoolableConnection, ICompzeDbConnection<SqliteCommand>
{
   ///<summary>Reads without side effects. A SQLite lock wait in a repeatable read can check cancellation between native attempts.</summary>
   Task<TResult> UseReadOnlyCommandAsync<TResult>(Func<SqliteCommand, Task<TResult>> read, CancellationToken cancellationToken);

   public static ICompzeSqliteConnection Create(string connString) => new CompzeSqliteConnection(connString);

   public sealed class CompzeSqliteConnection : ICompzeSqliteConnection
   {
      ///<summary>How long SQLite waits for a contended lock before giving up, instead of failing the instant the lock is unavailable.<br/>
      /// Turns transient writer contention into a short wait that almost always resolves.</summary>
      ///<remarks>Has no effect on shared-cache in-memory table locks: SQLite does not invoke the busy handler for those. The connection<br/>
      /// pool retries those.</remarks>
      const int BusyTimeoutMilliseconds = CancellableSqliteLockWait.ConfiguredBusyTimeoutMilliseconds;

      SqliteConnection Connection { get; }
      SqliteTransactionAsTheDecision? _transaction;
      readonly SqliteWriteGate _writeGate;
      readonly bool _isFileDatabase;

      internal CompzeSqliteConnection(string connectionString)
      {
         Connection = new SqliteConnection(connectionString);
         _isFileDatabase = new SqliteConnectionStringBuilder(connectionString).Mode != SqliteOpenMode.Memory;
         _writeGate = SqliteWriteGate.OfTheDatabase(connectionString);
      }

      ///<summary>Begins this connection's transaction, taking part in the ambient transaction as its decision, if there is an ambient<br/>
      /// transaction and the connection hasn't begun it yet: see <see cref="SqliteTransactionAsTheDecision"/>. Reads outside a transaction<br/>
      /// take no write gate, and run concurrently.</summary>
      void TakePartInAnyAmbientTransaction()
      {
         var ambientTransaction = Transaction.Current;
         if(ambientTransaction == null) return;

         _transaction ??= SqliteTransactionAsTheDecision.Begin(Connection, _writeGate, ambientTransaction);
         AssertTakesPartIn(ambientTransaction);
      }

      ///<summary>As <see cref="TakePartInAnyAmbientTransaction"/>, holding no thread while another transaction holds the write gate.</summary>
      async Task TakePartInAnyAmbientTransactionAsync(CancellationToken cancellationToken)
      {
         var ambientTransaction = Transaction.Current;
         if(ambientTransaction == null) return;

         if(_transaction == null)
         {
            await _writeGate.TakeAsync(cancellationToken).caf();
            _transaction = SqliteTransactionAsTheDecision.BeginWithTheGateTaken(Connection, _writeGate, ambientTransaction, cancellationToken);
         }
         AssertTakesPartIn(ambientTransaction);
      }

      void AssertTakesPartIn(Transaction ambientTransaction) =>
         Contract.State.Assert(_transaction!.AmbientTransaction.Equals(ambientTransaction),
                               () => $"A SQLite connection taking part in transaction {_transaction.AmbientTransaction.TransactionInformation.LocalIdentifier} was used in another one, {ambientTransaction.TransactionInformation.LocalIdentifier}.");

      ///<remarks>Taking part in the ambient transaction is deliberately not done here. The connection pool opens the connection while<br/>
      /// holding its per-transaction monitor, and taking part takes the <see cref="SqliteWriteGate"/>: taking the gate under that monitor<br/>
      /// would invert against threads that hold the gate and then need the monitor. <see cref="CreateCommand"/> takes part instead,<br/>
      /// idempotently, and it runs after the pool has released the monitor.</remarks>
      ///<remarks>Configuring the connection is its first use of the database, which opens its WAL: see<br/>
      /// <see cref="SharedMemoryFileOfAnExitedProcess"/> for why that may have to wait.</remarks>
      public void Open()
      {
         Contract.State.NotDisposed(_disposed, this);
         Connection.Open();
         SharedMemoryFileOfAnExitedProcess.WaitOutItsMapping(Connection, ConfigureConnection);
      }

      public async Task OpenAsync(CancellationToken cancellationToken)
      {
         Contract.State.NotDisposed(_disposed, this);
         await Connection.OpenAsync(cancellationToken).caf();
         await SharedMemoryFileOfAnExitedProcess.WaitOutItsMappingAsync(Connection, () => ConfigureConnectionAsync(cancellationToken), cancellationToken).caf();
      }

      ///<remarks>Runs before the connection takes part in any transaction: journal_mode cannot be changed inside a transaction.<br/>
      /// Each pragma is a command of its own: a pragma returns its value, and Microsoft.Data.Sqlite's ExecuteNonQuery ignores the<br/>
      /// failure of each statement that follows one with result columns, so a failed journal_mode or synchronous went unseen.</remarks>
      void ConfigureConnection()
      {
         foreach(var pragma in ConfigurationPragmas)
         {
            using var command = Connection.CreateCommand();
            command.CommandText = pragma;
            command.ExecuteNonQuery();
         }
      }

      async Task ConfigureConnectionAsync(CancellationToken cancellationToken)
      {
         foreach(var pragma in ConfigurationPragmas)
         {
            var command = Connection.CreateCommand();
            await using var _ = command.caf();
            command.CommandText = pragma;
            await command.ExecuteNonQueryAsync(cancellationToken).caf();
         }
      }

      ///<remarks>WAL lets readers run concurrently with the single writer, so a read-then-write transaction never deadlocks a committing<br/>
      /// writer the way the default rollback journal does. synchronous=NORMAL is the safe companion to WAL: it stops fsync-ing on every<br/>
      /// commit (only checkpoints fsync), which under concurrent load is what otherwise makes a writer hold the single write lock across<br/>
      /// a slow disk flush and starve everyone else waiting for it. Both are unavailable/irrelevant for in-memory databases, which rely on<br/>
      /// the connection pool's transient-lock retry.</remarks>
      IReadOnlyList<string> ConfigurationPragmas =>
         _isFileDatabase
            ? [$"PRAGMA busy_timeout={BusyTimeoutMilliseconds};", "PRAGMA journal_mode=WAL;", "PRAGMA synchronous=NORMAL;"]
            : [$"PRAGMA busy_timeout={BusyTimeoutMilliseconds};"];


      public SqliteCommand CreateCommand()
      {
         Contract.State.NotDisposed(_disposed, this);
         TakePartInAnyAmbientTransaction();
         return CreateCommandInAnyTransaction();
      }

      public async Task<SqliteCommand> CreateCommandAsync(CancellationToken cancellationToken)
      {
         Contract.State.NotDisposed(_disposed, this);
         await TakePartInAnyAmbientTransactionAsync(cancellationToken).caf();
         return CreateCommandInAnyTransaction();
      }

      public async Task<TResult> UseReadOnlyCommandAsync<TResult>(Func<SqliteCommand, Task<TResult>> read, CancellationToken cancellationToken)
      {
         var connection = (ICompzeDbConnection<SqliteCommand>)this;
         if(!cancellationToken.CanBeCanceled) return await connection.UseCommandAsync(read, cancellationToken).caf();

         using var wait = new CancellableSqliteLockWait(Connection, cancellationToken);
         //Microsoft.Data.Sqlite executes a read synchronously. Interrupt a running scan on this connection only;
         //the pool keeps the connection exclusive until this registration and its callback have finished.
         using var interrupt = cancellationToken.Register(() => SQLitePCL.raw.sqlite3_interrupt(Connection.Handle));
         while(true)
         {
            cancellationToken.ThrowIfCancellationRequested();
            try { return await connection.UseCommandAsync(read, cancellationToken).caf(); }
            catch(SqliteException interrupted) when(interrupted.SqliteErrorCode == SQLitePCL.raw.SQLITE_INTERRUPT && cancellationToken.IsCancellationRequested)
            {
               throw new OperationCanceledException(interrupted.Message, interrupted, cancellationToken);
            }
            catch(SqliteException conflict) when(SqlExceptions.Sqlite.IsTransientLockConflict(conflict))
            {
               if(!wait.MayRetry()) throw;
            }
         }
      }

      SqliteCommand CreateCommandInAnyTransaction()
      {
         var command = Connection.CreateCommand();
         _transaction?.Includes(command);
         return command;
      }

      bool _disposed = false;
      public void Dispose()
      {
         if(!_disposed)
         {
            _disposed = true;
            AssertTheTransactionHasEnded();
            _transaction?.Dispose();
            Connection.Dispose();
         }
      }

      public async ValueTask DisposeAsync()
      {
         if(!_disposed)
         {
            _disposed = true;
            AssertTheTransactionHasEnded();
            _transaction?.Dispose();
            await Connection.DisposeAsync().caf();
         }
      }

      void AssertTheTransactionHasEnded() =>
         Contract.State.Assert(_transaction is not { HasEnded: false }, () => "A SQLite connection was disposed while its transaction hadn't committed or rolled back.");
   }
}
