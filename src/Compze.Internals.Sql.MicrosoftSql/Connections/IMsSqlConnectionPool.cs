using Compze.Internals.Sql.Common._internal;
using Compze.Internals.Sql.Common.Connections;
using Compze.Internals.Sql.MicrosoftSql.Commands;
using Microsoft.Data.SqlClient;
using Compze.Threading.Tasks;

namespace Compze.Internals.Sql.MicrosoftSql.Connections;

public interface IMsSqlConnectionPool : IDbConnectionPool<ICompzeMsSqlConnection, SqlCommand, SqlDataReader>
{
   bool IDbConnectionPool<ICompzeMsSqlConnection, SqlCommand, SqlDataReader>.IsCommandCancellation(System.Data.Common.DbException failure) =>
      failure is SqlException sql && SqlExceptions.MsSql.IsCommandCancellation(sql);

   bool IDbConnectionPool<ICompzeMsSqlConnection, SqlCommand, SqlDataReader>.IsCommandCancellation(InvalidOperationException failure) =>
      SqlExceptions.MsSql.IsCommandCancellation(failure);

   internal static IMsSqlConnectionPool CreateInstance(string connectionString) => CreateInstance(ConfiguredConnectionSource<SqlConnection, SqlConnectionStringBuilder>.For(connectionString, SqlConnection.ClearPool));
   internal static MsSqlConnectionPool CreateInstance(ConnectionSource<SqlConnection, SqlConnectionStringBuilder> connectionSource) => new(connectionSource);

   ///<summary>Where its connections to its database come from: what a caller needs to open a dedicated, long-held session to the same<br/>
   /// database, outside the pool's fresh-connection-per-operation model (the endpoint catalog's process lock is such a session).</summary>
   internal ConnectionSource<SqlConnection, SqlConnectionStringBuilder> ConnectionSource { get; }

   ///<summary>A pool of its own on this pool's database, of at most <paramref name="maxPoolSize"/> connections, which the server shows as<br/>
   /// <paramref name="applicationName"/>'s: see <see cref="ConnectionSource{TConnection,TSettings}.ForAPoolOfItsOwn"/>.</summary>
   IMsSqlConnectionPool APoolOfItsOwn(string applicationName, int maxPoolSize) =>
      CreateInstance(ConnectionSource.ForAPoolOfItsOwn(it =>
      {
         it.ApplicationName = applicationName;
         it.MinPoolSize = 0;
         it.MaxPoolSize = maxPoolSize;
      }));

   ///<summary>The source of sessions from a driver pool of their own on this pool's database, for sessions that hold a lock of the server's<br/>
   /// that a session holds until it releases it or ends, which the server shows as <paramref name="applicationName"/>'s. Whatever the<br/>
   /// database's own connections are configured with, the pool's size is the driver's default: it keeps no idle session for good, and has<br/>
   /// up to 100 at once, however many locks a process holds. It enlists in no transaction, since a lock is its own act.</summary>
   internal ConnectionSource<SqlConnection, SqlConnectionStringBuilder> SessionsThatHoldLocks(string applicationName) =>
      ConnectionSource.WithConnectionSettings(it =>
      {
         var theDriversDefaults = new SqlConnectionStringBuilder();
         it.ApplicationName = applicationName;
         it.MinPoolSize = theDriversDefaults.MinPoolSize;
         it.MaxPoolSize = theDriversDefaults.MaxPoolSize;
         it.Enlist = false;
      });

   ///<summary>A lock that a session on this pool's database holds, which <paramref name="takeTheLock"/> takes and <paramref name="releaseTheLock"/><br/>
   /// releases, on sessions from a driver pool of their own, which the server shows as <paramref name="applicationName"/>'s: see<br/>
   /// <see cref="SessionScopedLock{TConnection}"/>.</summary>
   internal SessionScopedLock<ICompzeMsSqlConnection> ASessionScopedLock(string applicationName, Action<ICompzeMsSqlConnection> takeTheLock, Action<ICompzeMsSqlConnection> releaseTheLock)
   {
      var sessionsOfTheLock = SessionsThatHoldLocks(applicationName);
      return new(() => ICompzeMsSqlConnection.Create(sessionsOfTheLock), takeTheLock, releaseTheLock);
   }

   internal sealed class MsSqlConnectionPool(ConnectionSource<SqlConnection, SqlConnectionStringBuilder> connectionSource)
      : DatabaseServerConnectionPool<ICompzeMsSqlConnection, SqlCommand, SqlDataReader>(connectionSource, () => ICompzeMsSqlConnection.Create(connectionSource)), IMsSqlConnectionPool
   {
      public ConnectionSource<SqlConnection, SqlConnectionStringBuilder> ConnectionSource { get; } = connectionSource;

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
   }
}
