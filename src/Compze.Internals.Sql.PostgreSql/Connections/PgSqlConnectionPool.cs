using Compze.Internals.Sql.Common._internal;
using Compze.Internals.Sql.Common.Connections;
using Compze.Internals.Sql.PostgreSql._private;
using Npgsql;

namespace Compze.Internals.Sql.PostgreSql.Connections;

public interface IPgSqlConnectionPool : IDbConnectionPool<ICompzeNpgsqlConnection, NpgsqlCommand, NpgsqlDataReader>
{
   bool IDbConnectionPool<ICompzeNpgsqlConnection, NpgsqlCommand, NpgsqlDataReader>.IsCommandCancellation(System.Data.Common.DbException failure) =>
      failure is PostgresException { SqlState: PostgresErrorCodes.QueryCanceled };

   internal static IPgSqlConnectionPool CreateInstance(string connectionString) => CreateInstance(ConfiguredConnectionSource<NpgsqlConnection, NpgsqlConnectionStringBuilder>.For(connectionString, NpgsqlConnection.ClearPool));
   internal static PgSqlConnectionPool CreateInstance(ConnectionSource<NpgsqlConnection, NpgsqlConnectionStringBuilder> connectionSource) => new(connectionSource.WithConnectionSettings(CompzePgSqlConnectionSettings.ApplyTo));

   ///<summary>Where its connections to its database come from, with the settings <see cref="CompzePgSqlConnectionSettings"/> applied: what a caller needs to<br/>
   /// open a dedicated, long-held session to the same database, outside the pool's fresh-connection-per-operation model (the endpoint catalog's<br/>
   /// process lock is such a session), with the settings the pool's own connections have.</summary>
   internal ConnectionSource<NpgsqlConnection, NpgsqlConnectionStringBuilder> ConnectionSource { get; }

   ///<summary>A pool of its own on this pool's database, of at most <paramref name="maxPoolSize"/> connections, which the server shows as<br/>
   /// <paramref name="applicationName"/>'s: see <see cref="ConnectionSource{TConnection,TSettings}.ForAPoolOfItsOwn"/>.</summary>
   IPgSqlConnectionPool APoolOfItsOwn(string applicationName, int maxPoolSize) =>
      CreateInstance(ConnectionSource.ForAPoolOfItsOwn(it =>
      {
         it.ApplicationName = applicationName;
         it.MinPoolSize = 0;
         it.MaxPoolSize = maxPoolSize;
      }));

   ///<summary>The source of sessions from a driver pool of their own on this pool's database, for sessions that hold a lock of the server's<br/>
   /// that a session holds until it releases it or ends, which the server shows as <paramref name="applicationName"/>'s. Whatever the<br/>
   /// database's own connections are configured with, the pool's size is the driver's default: it keeps no idle session for good, and has<br/>
   /// up to 100 at once, however many locks a process holds.</summary>
   internal ConnectionSource<NpgsqlConnection, NpgsqlConnectionStringBuilder> SessionsThatHoldLocks(string applicationName) =>
      ConnectionSource.WithConnectionSettings(it =>
      {
         var theDriversDefaults = new NpgsqlConnectionStringBuilder();
         it.ApplicationName = applicationName;
         it.MinPoolSize = theDriversDefaults.MinPoolSize;
         it.MaxPoolSize = theDriversDefaults.MaxPoolSize;
      });

   ///<summary>A lock that a session on this pool's database holds, which <paramref name="takeTheLock"/> takes and <paramref name="releaseTheLock"/><br/>
   /// releases, on sessions from a driver pool of their own, which the server shows as <paramref name="applicationName"/>'s: see<br/>
   /// <see cref="SessionScopedLock{TConnection}"/>.</summary>
   internal SessionScopedLock<ICompzeNpgsqlConnection> ASessionScopedLock(string applicationName, Action<ICompzeNpgsqlConnection> takeTheLock, Action<ICompzeNpgsqlConnection> releaseTheLock)
   {
      var sessionsOfTheLock = SessionsThatHoldLocks(applicationName);
      return new(() => ICompzeNpgsqlConnection.Create(sessionsOfTheLock), takeTheLock, releaseTheLock);
   }

   ///<summary>The pool of the connections of <paramref name="connectionSource"/>, which has Compze's settings: <see cref="CompzePgSqlConnectionSettings"/>.</summary>
   internal sealed class PgSqlConnectionPool(ConnectionSource<NpgsqlConnection, NpgsqlConnectionStringBuilder> connectionSource)
      : DatabaseServerConnectionPool<ICompzeNpgsqlConnection, NpgsqlCommand, NpgsqlDataReader>(connectionSource, () => ICompzeNpgsqlConnection.Create(connectionSource)), IPgSqlConnectionPool
   {
      public ConnectionSource<NpgsqlConnection, NpgsqlConnectionStringBuilder> ConnectionSource { get; } = connectionSource;
   }
}
