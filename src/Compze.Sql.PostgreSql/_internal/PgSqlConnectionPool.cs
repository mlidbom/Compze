using Compze.Sql.Common._internal;
using Compze.Sql.Common._internal.Abstractions;
using Compze.Sql.PostgreSql._private;
using Npgsql;

namespace Compze.Sql.PostgreSql._internal;

interface IPgSqlConnectionPool : IDbConnectionPool<ICompzeNpgsqlConnection, NpgsqlCommand>
{
   bool IDbConnectionPool<ICompzeNpgsqlConnection, NpgsqlCommand>.IsCommandCancellation(System.Data.Common.DbException failure) =>
      failure is PostgresException { SqlState: PostgresErrorCodes.QueryCanceled };

   public static IPgSqlConnectionPool CreateInstance(ConnectionStringSource connectionStringSource) => new PgSqlConnectionPool(connectionStringSource);
   public static IPgSqlConnectionPool CreateInstance(string connectionString) => CreateInstance(ConnectionStringSource.Immediate(() => connectionString));

   ///<summary>The connection string identifying the database this pool serves — what a caller needs to open a dedicated,<br/>
   /// long-held session against the same database, outside the pool's fresh-connection-per-operation model (the endpoint<br/>
   /// catalog's process lock is such a session). It is the <see cref="CompzePgSqlConnectionString"/>, so such a session<br/>
   /// gets the settings the pool's own connections have.</summary>
   string ConnectionString { get; }

   ///<inheritdoc cref="DatabaseServerConnectionPool{TConnection,TCommand}.ConnectionStringAsync"/>
   Task<string> ConnectionStringAsync(CancellationToken cancellationToken);

   ///<inheritdoc cref="DatabaseServerConnectionPool{TConnection,TCommand}.ClearPools"/>
   void ClearPools();

   ///<summary>A pool of its own on this pool's database, of at most <paramref name="maxPoolSize"/> connections, which the server shows as<br/>
   /// <paramref name="applicationName"/>'s: for operations that commit on their own and may run inside a unit of work, which no connection<br/>
   /// held by a unit of work may keep waiting. See <see cref="PoolsOfTheirOwn"/>.</summary>
   IPgSqlConnectionPool APoolOfItsOwn(string applicationName, int maxPoolSize) =>
      CreateInstance(ConnectionStringSource.Awaitable(() => ConnectionString, ConnectionStringAsync)
                                           .Derived(connectionString => PoolsOfTheirOwn.Record(connectionString,
                                                                                               new NpgsqlConnectionStringBuilder(connectionString) { ApplicationName = applicationName, MinPoolSize = 0, MaxPoolSize = maxPoolSize }.ConnectionString)));

   ///<summary>A lock that a session on this pool's database holds, which <paramref name="takeTheLock"/> takes, on sessions of its own that the<br/>
   /// server shows as <paramref name="applicationName"/>'s: see <see cref="SessionScopedLock{TConnection,TCommand}"/>.</summary>
   SessionScopedLock<ICompzeNpgsqlConnection, NpgsqlCommand> ASessionScopedLock(string applicationName, Action<ICompzeNpgsqlConnection> takeTheLock) =>
      new(CreateInstance(ConnectionStringSource.Awaitable(() => ConnectionString, ConnectionStringAsync)
                                               .Derived(connectionString => new NpgsqlConnectionStringBuilder(connectionString) { ApplicationName = applicationName, Pooling = false }.ConnectionString)),
          takeTheLock);

   public sealed class PgSqlConnectionPool(ConnectionStringSource configuredConnectionString)
      : DatabaseServerConnectionPool<ICompzeNpgsqlConnection, NpgsqlCommand>(configuredConnectionString.Derived(CompzePgSqlConnectionString.From), ICompzeNpgsqlConnection.Create), IPgSqlConnectionPool
   {
      protected override void ClearDriverPool(string connectionString)
      {
         using var connection = new NpgsqlConnection(connectionString);
         NpgsqlConnection.ClearPool(connection);
      }
   }
}
