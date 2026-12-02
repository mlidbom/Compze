using System.Data.Common;

namespace Compze.Tests.Infrastructure.Sql;

public sealed partial class ServerDatabaseCommandBlocker
{
   ///<summary>The independent session holding a lock, and the SQL its server uses to take that lock, wait for
   /// it, observe the wait and disconnect the session waiting for it.</summary>
   abstract class ServerLock : IAsyncDisposable
   {
      internal abstract DbConnection Holder { get; }
      internal bool SharesDatabaseWith(DbConnection connection) =>
         connection.GetType() == Holder.GetType() && connection.DataSource == Holder.DataSource && connection.Database == Holder.Database;

      internal abstract string SqlToTakeTheLock { get; }
      internal abstract string SqlToWaitForTheLock { get; }
      internal abstract string SqlCountingBlockedSessions(int waiter);
      internal abstract int SessionId(DbConnection connection);
      internal abstract Task DisconnectAsync(int waiter);
      public ValueTask DisposeAsync() => Holder.DisposeAsync();
   }
}
