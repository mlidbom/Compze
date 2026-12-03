using System.Data.Common;
using System.Globalization;
using Compze.DbPool.ServiceClient._internal;

namespace Compze.DbPool.Service._private.Engines;

///<summary>A SQL instance the service may own and lend databases on, as its engine has it done: the lock that makes the service its only<br/>
/// owner, the reservation table's SQL, and creating, emptying and dropping the databases it lends. The service's own connections, but for<br/>
/// the ownership connection, are opened for one statement each, with no driver pool, so that they leave no connection open to a database.</summary>
abstract class ServedSqlInstance
{
   ///<summary>How long a statement that creates, empties or drops a database may run: long enough for a server a test suite keeps busy,<br/>
   /// and short enough that a reset waiting for a lock nobody releases ends, and its database is retired.</summary>
   static readonly TimeSpan PatienceWithAStatement = TimeSpan.FromMinutes(2);

   protected ServedSqlInstance(string masterConnectionString) => MasterConnectionString = masterConnectionString;

   ///<summary>A login that may create and drop databases, to the instance's master database.</summary>
   protected string MasterConnectionString { get; }

   internal abstract SqlEngine Engine { get; }

   ///<summary>The instance as a log names it: its server and port, never its credentials.</summary>
   internal abstract string Description { get; }

   ///<summary>A new, closed connection to the instance's master database that no driver pool shares: the ownership connection, which holds<br/>
   /// the lock named <paramref name="lockName"/> and makes every write to the reservation table. When it ends, the lock ends with it. It goes by<br/>
   /// the lock's name, as the application connected, so that it can be told from the service's other connections.</summary>
   internal abstract DbConnection NewOwnershipConnection(string lockName);

   ///<summary>SQL that takes the lock named <paramref name="lockName"/> on the connection's session, without waiting, and selects 1 when it<br/>
   /// did and 0 when another session holds it.</summary>
   internal abstract string TryTakeTheLock(string lockName);

   ///<summary>The statements that create the reservation table of <paramref name="poolName"/> where it doesn't exist: the tables<br/>
   /// <see cref="Table"/> names, with the columns <see cref="Instances.ReservationTable"/> reads and writes.</summary>
   internal abstract IReadOnlyList<string> CreateTheReservationTableIfMissing(string poolName);

   ///<summary>The name of <paramref name="table"/>, <c>pools</c> or <c>databases</c>, of <paramref name="poolName"/>'s reservation table, as SQL<br/>
   /// on the ownership connection names it.</summary>
   internal abstract string Table(string poolName, string table);

   ///<summary>SQL that selects the server's current time, in UTC.</summary>
   internal abstract string SelectTheServersUtcNow { get; }

   ///<summary>The connection string a pool's users connect to <paramref name="databaseName"/> with.</summary>
   internal abstract string ConnectionStringFor(string databaseName);

   ///<summary>Creates the database, or empties it if it exists.</summary>
   internal abstract void CreateEmptyDatabase(string databaseName, CancellationToken cancellationToken);

   ///<summary>Empties the database.</summary>
   internal abstract void ResetDatabase(string databaseName, CancellationToken cancellationToken);

   ///<summary>Drops the database unless a connection to it is open: returns whether it no longer exists.</summary>
   internal abstract bool TryDropUnusedDatabase(string databaseName, CancellationToken cancellationToken);

   ///<summary>SQL that selects the name of every database on the instance.</summary>
   protected abstract string SelectTheNameOfEveryDatabase { get; }

   ///<summary>A new connection that no driver pool shares, to <paramref name="databaseName"/>, or to the master database when it is null.</summary>
   protected abstract DbConnection NewUnpooledConnection(string? databaseName);

   ///<summary>The names of the databases on the instance whose names start with <paramref name="prefix"/>.</summary>
   internal IReadOnlyList<string> NamesOfDatabasesStartingWith(string prefix)
   {
      using var connection = NewUnpooledConnection(null);
      connection.Open();
      using var command = CommandOn(connection, SelectTheNameOfEveryDatabase);
      using var reader = command.ExecuteReader();
      var names = new List<string>();
      while(reader.Read()) names.Add(reader.GetString(0));
      return [..names.Where(name => name.StartsWith(prefix, StringComparison.Ordinal))];
   }

   ///<summary>Runs <paramref name="sql"/> on <paramref name="databaseName"/>, or on the master database when it is null.</summary>
   protected void Execute(string? databaseName, string sql, CancellationToken cancellationToken)
   {
      using var connection = NewUnpooledConnection(databaseName);
      connection.Open();
      using var command = CommandOn(connection, sql);
      using var cancelling = cancellationToken.Register(command.Cancel);
      command.ExecuteNonQuery();
   }

   ///<summary>Runs <paramref name="sql"/> on the master database, and returns the number it selects.</summary>
   protected long ScalarOnMaster(string sql)
   {
      using var connection = NewUnpooledConnection(null);
      connection.Open();
      using var command = CommandOn(connection, sql);
      return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
   }

   static DbCommand CommandOn(DbConnection connection, string sql)
   {
      var command = connection.CreateCommand();
      command.CommandText = sql;
      command.CommandTimeout = (int)PatienceWithAStatement.TotalSeconds;
      return command;
   }
}
