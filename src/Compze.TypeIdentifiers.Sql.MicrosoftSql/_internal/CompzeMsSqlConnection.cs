using Compze.Contracts;
using Compze.TypeIdentifiers.Sql.Common._internal;
using Compze.TypeIdentifiers.Sql.Common._internal.Abstractions;
using Compze.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace Compze.TypeIdentifiers.Sql.MicrosoftSql._internal;

interface ICompzeMsSqlConnection : IPoolableConnection, ICompzeDbConnection<SqlCommand, SqlDataReader>
{
   public static ICompzeMsSqlConnection Create(ConnectionSource<SqlConnection, SqlConnectionStringBuilder> source) => new CompzeMsSqlConnection(source);

   ///<summary>A connection to SQL Server. Opened in an ambient transaction, it takes part in it as its one durable resource, through<br/>
   /// SqlClient's own enlistment, which commits as the transaction's decision.</summary>
   public sealed class CompzeMsSqlConnection : ICompzeMsSqlConnection
   {
      const string Description = "a SQL Server connection";

      readonly ConnectionSource<SqlConnection, SqlConnectionStringBuilder> _source;
      SqlConnection? _connection;

      internal CompzeMsSqlConnection(ConnectionSource<SqlConnection, SqlConnectionStringBuilder> source) => _source = source;

      SqlConnection Connection => _connection._assert().NotNull();

      public void Open()
      {
         try
         {
            _connection = _source.Open();
         }
         catch(NotSupportedException refusal) //.NET's refusal to make the transaction distributed, which a second durable resource requires.
         {
            throw new DurableResourceAlreadyInTheTransactionException(Description, refusal);
         }
      }

      public async Task OpenAsync(CancellationToken cancellationToken)
      {
         try
         {
            _connection = await _source.OpenAsync(cancellationToken).caf();
         }
         catch(NotSupportedException refusal) //.NET's refusal to make the transaction distributed, which a second durable resource requires.
         {
            throw new DurableResourceAlreadyInTheTransactionException(Description, refusal);
         }
      }

      public SqlCommand CreateCommand() => Connection.CreateCommand();

      public void Dispose() => _connection?.Dispose();

      public ValueTask DisposeAsync() => _connection?.DisposeAsync() ?? ValueTask.CompletedTask;

      public void ThrowAwayItsSession()
      {
         if(_connection != null) _source.ThrowAway(_connection);
      }
   }
}
