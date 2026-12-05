using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.Abstractions;
using Microsoft.Data.SqlClient;
using Compze.Threading.Tasks;

namespace Compze.Sql.MicrosoftSql._internal;

interface IMsSqlConnectionPool : IDbConnectionPool<ICompzeMsSqlConnection, SqlCommand>
{
   bool IDbConnectionPool<ICompzeMsSqlConnection, SqlCommand>.IsCommandCancellation(System.Data.Common.DbException failure) =>
      failure is SqlException sql && SqlExceptions.MsSql.IsCommandCancellation(sql);

   bool IDbConnectionPool<ICompzeMsSqlConnection, SqlCommand>.IsCommandCancellation(InvalidOperationException failure) =>
      SqlExceptions.MsSql.IsCommandCancellation(failure);

   static IMsSqlConnectionPool CreateInstance(string connectionString) => CreateInstance(ConnectionStringSource.Immediate(() => connectionString));
   static MsSqlConnectionPool CreateInstance(ConnectionStringSource connectionStringSource) => new(connectionStringSource);

   ///<summary>The connection string identifying the database this pool serves — what a caller needs to open a dedicated,<br/>
   /// long-held session against the same database, outside the pool's fresh-connection-per-operation model (the endpoint<br/>
   /// catalog's process lock is such a session).</summary>
   string ConnectionString { get; }

   ///<inheritdoc cref="DatabaseServerConnectionPool{TConnection,TCommand}.ConnectionStringAsync"/>
   Task<string> ConnectionStringAsync(CancellationToken cancellationToken);

   ///<inheritdoc cref="DatabaseServerConnectionPool{TConnection,TCommand}.ClearPools"/>
   void ClearPools();

   ///<summary>A pool of its own on this pool's database, of at most <paramref name="maxPoolSize"/> connections, which the server shows as<br/>
   /// <paramref name="applicationName"/>'s: for operations that commit on their own and may run inside a unit of work, which no connection<br/>
   /// held by a unit of work may keep waiting. See <see cref="PoolsOfTheirOwn"/>.</summary>
   IMsSqlConnectionPool APoolOfItsOwn(string applicationName, int maxPoolSize) =>
      CreateInstance(ConnectionStringSource.Awaitable(() => ConnectionString, ConnectionStringAsync)
                                           .Derived(connectionString => PoolsOfTheirOwn.Record(connectionString,
                                                                                               new SqlConnectionStringBuilder(connectionString) { ApplicationName = applicationName, MinPoolSize = 0, MaxPoolSize = maxPoolSize }.ConnectionString)));

   ///<summary>A lock that a session on this pool's database holds, which <paramref name="takeTheLock"/> takes, on sessions of its own that the<br/>
   /// server shows as <paramref name="applicationName"/>'s: see <see cref="SessionScopedLock{TConnection,TCommand}"/>.</summary>
   SessionScopedLock<ICompzeMsSqlConnection, SqlCommand> ASessionScopedLock(string applicationName, Action<ICompzeMsSqlConnection> takeTheLock) =>
      new(CreateInstance(ConnectionStringSource.Awaitable(() => ConnectionString, ConnectionStringAsync)
                                               .Derived(connectionString => new SqlConnectionStringBuilder(connectionString) { ApplicationName = applicationName, Pooling = false }.ConnectionString)),
          takeTheLock);

   public sealed class MsSqlConnectionPool(ConnectionStringSource configuredConnectionString)
      : DatabaseServerConnectionPool<ICompzeMsSqlConnection, SqlCommand>(configuredConnectionString, ICompzeMsSqlConnection.Create), IMsSqlConnectionPool
   {
      public override async Task<TResult> UseConnectionAsync<TResult>(Func<ICompzeMsSqlConnection, Task<TResult>> func, CancellationToken cancellationToken)
      {
         try
         {
            return await base.UseConnectionAsync(func, cancellationToken).caf();
         }
         catch(SqlException failure) when(cancellationToken.IsCancellationRequested && SqlExceptions.MsSql.IsCommandCancellation(failure))
         {
            throw new OperationCanceledException(failure.Message, failure, cancellationToken);
         }
         catch(InvalidOperationException failure) when(cancellationToken.IsCancellationRequested && SqlExceptions.MsSql.IsCommandCancellation(failure))
         {
            throw new OperationCanceledException(failure.Message, failure, cancellationToken);
         }
      }

      protected override void ClearDriverPool(string connectionString)
      {
         using var connection = new SqlConnection(connectionString);
         SqlConnection.ClearPool(connection);
      }
   }
}
