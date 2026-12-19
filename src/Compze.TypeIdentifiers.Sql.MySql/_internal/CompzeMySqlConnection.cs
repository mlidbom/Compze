using Compze.TypeIdentifiers.Sql.Common._internal;
using System.Transactions;
using Compze.Contracts;
using Compze.TypeIdentifiers.Sql.Common._internal.Abstractions;
using Compze.Threading.Tasks;
using Compze.TypeIdentifiers.Sql.MySql._private;
using MySqlConnector;

namespace Compze.TypeIdentifiers.Sql.MySql._internal;

interface ICompzeMySqlConnection : IPoolableConnection, ICompzeDbConnection<MySqlCommand, MySqlDataReader>
{
   public static ICompzeMySqlConnection Create(ConnectionSource<MySqlConnection, MySqlConnectionStringBuilder> source) => new CompzeMySqlConnection(source);

   ///<summary>A connection to MySQL. Opened in an ambient transaction, it begins a transaction of its own, which takes part in the<br/>
   /// ambient one as its decision (<see cref="MySqlTransactionAsTheDecision"/>), and every command it creates runs in it.</summary>
   public sealed class CompzeMySqlConnection : ICompzeMySqlConnection
   {
      readonly ConnectionSource<MySqlConnection, MySqlConnectionStringBuilder> _source;
      MySqlConnection? _connection;
      MySqlTransactionAsTheDecision? _transaction;

      internal CompzeMySqlConnection(ConnectionSource<MySqlConnection, MySqlConnectionStringBuilder> source) => _source = source;

      MySqlConnection Connection => _connection._assert().NotNull();

      public void Open()
      {
         var ambientTransaction = Transaction.Current;
         _connection = _source.Open();
         if(ambientTransaction != null) _transaction = new MySqlTransactionAsTheDecision(MySqlTransactionAsTheDecision.BeginDatabaseTransaction(_connection, ambientTransaction), ambientTransaction);
      }

      public async Task OpenAsync(CancellationToken cancellationToken)
      {
         var ambientTransaction = Transaction.Current;
         _connection = await _source.OpenAsync(cancellationToken).caf();
         if(ambientTransaction != null) _transaction = new MySqlTransactionAsTheDecision(await MySqlTransactionAsTheDecision.BeginDatabaseTransactionAsync(_connection, ambientTransaction, cancellationToken).caf(), ambientTransaction);
      }

      public MySqlCommand CreateCommand()
      {
         var command = Connection.CreateCommand();
         _transaction?.Includes(command);
         return command;
      }

      public void Dispose()
      {
         AssertTheTransactionHasEnded();
         _transaction?.Dispose();
         _connection?.Dispose();
      }

      public async ValueTask DisposeAsync()
      {
         AssertTheTransactionHasEnded();
         _transaction?.Dispose();
         if(_connection != null) await _connection.DisposeAsync().caf();
      }

      public void ThrowAwayItsSession()
      {
         AssertTheTransactionHasEnded();
         _transaction?.Dispose();
         if(_connection != null) _source.ThrowAway(_connection);
      }

      void AssertTheTransactionHasEnded() =>
         Contract.State.Assert(_transaction is not { HasEnded: false }, () => "A MySQL connection was disposed while its transaction hadn't committed or rolled back.");
   }
}
