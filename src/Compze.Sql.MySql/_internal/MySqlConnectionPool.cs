using Compze.Threading.Tasks;
using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.Abstractions;
using Compze.Sql.MySql._private;
using MySqlConnector;

namespace Compze.Sql.MySql._internal;

interface IMySqlConnectionPool : IDbConnectionPool<ICompzeMySqlConnection, MySqlCommand>
{
   bool IDbConnectionPool<ICompzeMySqlConnection, MySqlCommand>.IsCommandCancellation(System.Data.Common.DbException failure) =>
      failure is MySqlException mysql && SqlExceptions.MySql.IsCommandCancellation(mysql);

   static IMySqlConnectionPool CreateInstance(string connectionString) => CreateInstance(ConnectionStringSource.Immediate(() => connectionString));
   static MySqlConnectionPool CreateInstance(ConnectionStringSource connectionStringSource) => new(connectionStringSource);

   ///<summary>The connection string identifying the database this pool serves — what a caller needs to open a dedicated,<br/>
   /// long-held session against the same database, outside the pool's fresh-connection-per-operation model (the endpoint<br/>
   /// catalog's process lock is such a session). It is the <see cref="CompzeMySqlConnectionString"/>, so such a session<br/>
   /// gets the settings the pool's own connections have.</summary>
   string ConnectionString { get; }

   ///<inheritdoc cref="DatabaseServerConnectionPool{TConnection,TCommand}.ConnectionStringAsync"/>
   Task<string> ConnectionStringAsync(CancellationToken cancellationToken);

   ///<inheritdoc cref="DatabaseServerConnectionPool{TConnection,TCommand}.ClearPools"/>
   void ClearPools();

   ///<summary>A pool of its own on this pool's database, of at most <paramref name="maxPoolSize"/> connections, which the server shows as<br/>
   /// <paramref name="applicationName"/>'s: for operations that commit on their own and may run inside a unit of work, which no connection<br/>
   /// held by a unit of work may keep waiting. See <see cref="PoolsOfTheirOwn"/>.</summary>
   IMySqlConnectionPool APoolOfItsOwn(string applicationName, int maxPoolSize) =>
      CreateInstance(ConnectionStringSource.Awaitable(() => ConnectionString, ConnectionStringAsync)
                                           .Derived(connectionString => PoolsOfTheirOwn.Record(connectionString,
                                                                                               new MySqlConnectionStringBuilder(connectionString) { ApplicationName = applicationName, MinimumPoolSize = 0, MaximumPoolSize = (uint)maxPoolSize }.ConnectionString)));

   ///<summary>A lock that a session on this pool's database holds, which <paramref name="takeTheLock"/> takes, on sessions of its own that the<br/>
   /// server shows as <paramref name="applicationName"/>'s: see <see cref="SessionScopedLock{TConnection,TCommand}"/>.</summary>
   SessionScopedLock<ICompzeMySqlConnection, MySqlCommand> ASessionScopedLock(string applicationName, Action<ICompzeMySqlConnection> takeTheLock) =>
      new(CreateInstance(ConnectionStringSource.Awaitable(() => ConnectionString, ConnectionStringAsync)
                                               .Derived(connectionString => new MySqlConnectionStringBuilder(connectionString) { ApplicationName = applicationName, Pooling = false }.ConnectionString)),
          takeTheLock);

   public sealed class MySqlConnectionPool(ConnectionStringSource configuredConnectionString)
      : DatabaseServerConnectionPool<ICompzeMySqlConnection, MySqlCommand>(configuredConnectionString.Derived(CompzeMySqlConnectionString.From), ICompzeMySqlConnection.Create), IMySqlConnectionPool
   {
      public override async Task<TResult> UseConnectionAsync<TResult>(Func<ICompzeMySqlConnection, Task<TResult>> func, CancellationToken cancellationToken)
      {
         try
         {
            return await base.UseConnectionAsync(func, cancellationToken).caf();
         }
         catch(MySqlException failure) when(cancellationToken.IsCancellationRequested && SqlExceptions.MySql.IsCommandCancellation(failure))
         {
            throw new OperationCanceledException(failure.Message, failure, cancellationToken);
         }
      }

      protected override void ClearDriverPool(string connectionString)
      {
         using var connection = new MySqlConnection(connectionString);
         MySqlConnection.ClearPool(connection);
      }
   }
}
