using Compze.Threading.Tasks;
using Compze.Internals.Sql.Common._internal;
using Compze.Internals.Sql.Common.Connections;
using Compze.Internals.Sql.MySql._private;
using Compze.Internals.Sql.MySql.Commands;
using MySqlConnector;

namespace Compze.Internals.Sql.MySql.Connections;

public interface IMySqlConnectionPool : IDbConnectionPool<ICompzeMySqlConnection, MySqlCommand, MySqlDataReader>
{
   bool IDbConnectionPool<ICompzeMySqlConnection, MySqlCommand, MySqlDataReader>.IsCommandCancellation(System.Data.Common.DbException failure) =>
      failure is MySqlException mysql && SqlExceptions.MySql.IsCommandCancellation(mysql);

   internal static IMySqlConnectionPool CreateInstance(string connectionString) => CreateInstance(ConfiguredConnectionSource<MySqlConnection, MySqlConnectionStringBuilder>.For(connectionString, MySqlConnection.ClearPool));
   internal static MySqlConnectionPool CreateInstance(ConnectionSource<MySqlConnection, MySqlConnectionStringBuilder> connectionSource) => new(connectionSource.WithConnectionSettings(CompzeMySqlConnectionSettings.ApplyTo));

   ///<summary>Where its connections to its database come from, with the settings <see cref="CompzeMySqlConnectionSettings"/> applied: what a caller needs to<br/>
   /// open a dedicated, long-held session to the same database, outside the pool's fresh-connection-per-operation model (the endpoint catalog's<br/>
   /// process lock is such a session), with the settings the pool's own connections have.</summary>
   internal ConnectionSource<MySqlConnection, MySqlConnectionStringBuilder> ConnectionSource { get; }

   ///<summary>A pool of its own on this pool's database, of at most <paramref name="maxPoolSize"/> connections, which the server shows as<br/>
   /// <paramref name="applicationName"/>'s: see <see cref="ConnectionSource{TConnection,TSettings}.ForAPoolOfItsOwn"/>.</summary>
   IMySqlConnectionPool APoolOfItsOwn(string applicationName, int maxPoolSize) =>
      CreateInstance(ConnectionSource.ForAPoolOfItsOwn(it =>
      {
         it.ApplicationName = applicationName;
         it.MinimumPoolSize = 0;
         it.MaximumPoolSize = (uint)maxPoolSize;
      }));

   ///<summary>The source of sessions from a driver pool of their own on this pool's database, for sessions that hold a lock of the server's<br/>
   /// that a session holds until it releases it or ends, which the server shows as <paramref name="applicationName"/>'s. Whatever the<br/>
   /// database's own connections are configured with, the pool's size is the driver's default: it keeps no idle session for good, and has<br/>
   /// up to 100 at once, however many locks a process holds.</summary>
   internal ConnectionSource<MySqlConnection, MySqlConnectionStringBuilder> SessionsThatHoldLocks(string applicationName) =>
      ConnectionSource.WithConnectionSettings(it =>
      {
         var theDriversDefaults = new MySqlConnectionStringBuilder();
         it.ApplicationName = applicationName;
         it.MinimumPoolSize = theDriversDefaults.MinimumPoolSize;
         it.MaximumPoolSize = theDriversDefaults.MaximumPoolSize;
      });

   ///<summary>A lock that a session on this pool's database holds, which <paramref name="takeTheLock"/> takes and <paramref name="releaseTheLock"/><br/>
   /// releases, on sessions from a driver pool of their own, which the server shows as <paramref name="applicationName"/>'s: see<br/>
   /// <see cref="SessionScopedLock{TConnection}"/>.</summary>
   internal SessionScopedLock<ICompzeMySqlConnection> ASessionScopedLock(string applicationName, Action<ICompzeMySqlConnection> takeTheLock, Action<ICompzeMySqlConnection> releaseTheLock)
   {
      var sessionsOfTheLock = SessionsThatHoldLocks(applicationName);
      return new(() => ICompzeMySqlConnection.Create(sessionsOfTheLock), takeTheLock, releaseTheLock);
   }

   ///<summary>The pool of the connections of <paramref name="connectionSource"/>, which has Compze's settings: <see cref="CompzeMySqlConnectionSettings"/>.</summary>
   internal sealed class MySqlConnectionPool(ConnectionSource<MySqlConnection, MySqlConnectionStringBuilder> connectionSource)
      : DatabaseServerConnectionPool<ICompzeMySqlConnection, MySqlCommand, MySqlDataReader>(connectionSource, () => ICompzeMySqlConnection.Create(connectionSource)), IMySqlConnectionPool
   {
      public ConnectionSource<MySqlConnection, MySqlConnectionStringBuilder> ConnectionSource { get; } = connectionSource;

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
   }
}
