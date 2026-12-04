using System.Data.Common;
using System.Globalization;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private.Engines;

///<summary>A SQL instance the service may own and lend databases on, as its engine has it done: the lock that makes the service its only<br/>
/// owner, and creating, emptying and dropping the databases it lends. The service's own connections, but for the ownership connection, are<br/>
/// to the master database, from a driver pool, so that they leave no connection open to a database it lends: but on PostgreSQL, which<br/>
/// empties a database on a connection to it, of its own. Its SQL runs asynchronously, so that a statement the server takes long over holds no<br/>
/// thread of the service's.</summary>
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
   /// the lock named <paramref name="lockName"/>. When it ends, the lock ends with it. It goes by<br/>
   /// <see cref="NameOfTheOwnershipConnection"/>, as the application connected, so that it can be told from the service's other connections,<br/>
   /// and another service that finds the lock held can name the service that holds it.</summary>
   internal abstract DbConnection NewOwnershipConnection(string lockName);

   ///<summary>The name the ownership connection of the lock <paramref name="lockName"/> goes by: the lock's name, this machine's, and this<br/>
   /// process's id, such as <c>Compze.DbPool:compze_dbpool on THREADRIPPER, process 32456</c>. PostgreSQL keeps the first 63 characters.</summary>
   protected static string NameOfTheOwnershipConnection(string lockName) => $"{lockName} on {Environment.MachineName}, process {Environment.ProcessId}";

   ///<summary>The session that holds the lock named <paramref name="lockName"/>, as the instance tells it, run on <paramref name="connection"/>:<br/>
   /// the name its connection goes by, and where it connected from. Another service's, when this one couldn't take the lock.</summary>
   internal async Task<string> DescriptionOfTheSessionHoldingTheLockAsync(DbConnection connection, string lockName, CancellationToken cancellationToken)
   {
      using var command = connection.CreateCommand();
      command.CommandText = SqlThatSelectsTheSessionHoldingTheLock(lockName);
      using var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
      if(!await reader.ReadAsync(cancellationToken).caf()) return "a connection that has ended since";
      var connectionName = await reader.IsDBNullAsync(0, cancellationToken).caf() ? "a connection that goes by no name" : $"the connection '{reader.GetString(0)}'";
      return $"{connectionName}, from {reader.GetString(1)}";
   }

   ///<summary>SQL that selects the session that holds the lock named <paramref name="lockName"/>, if any: the name its connection goes by,<br/>
   /// and where it connected from.</summary>
   protected abstract string SqlThatSelectsTheSessionHoldingTheLock(string lockName);

   ///<summary>Takes the lock named <paramref name="lockName"/> on the session of <paramref name="ownershipConnection"/>, without waiting:<br/>
   /// returns whether it did, false when another session holds it.</summary>
   internal async Task<bool> TryTakeTheLockAsync(DbConnection ownershipConnection, string lockName, CancellationToken cancellationToken)
   {
      using var command = ownershipConnection.CreateCommand();
      command.CommandText = SqlThatTriesToTakeTheLock(lockName);
      return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken).caf(), CultureInfo.InvariantCulture) == 1;
   }

   ///<summary>SQL that takes the lock named <paramref name="lockName"/> on the connection's session, without waiting, and selects 1 when it<br/>
   /// did and 0 when another session holds it.</summary>
   protected abstract string SqlThatTriesToTakeTheLock(string lockName);

   ///<summary>The connection string a pool's users connect to <paramref name="databaseName"/> with.</summary>
   internal abstract string ConnectionStringFor(string databaseName);

   ///<summary>Creates the database, or empties it if it exists.</summary>
   internal abstract Task CreateEmptyDatabaseAsync(string databaseName, CancellationToken cancellationToken);

   ///<summary>Empties the database.</summary>
   internal abstract Task ResetDatabaseAsync(string databaseName, CancellationToken cancellationToken);

   ///<summary>Creates the tables of a pool's schema in the empty database <paramref name="databaseName"/>: runs <paramref name="statements"/>, each<br/>
   /// a command of its own, in their order.</summary>
   internal Task SetUpAsync(string databaseName, IReadOnlyList<string> statements, CancellationToken cancellationToken) =>
      InTheDatabaseAsync(databaseName, connection => ExecuteEachAsync(connection, statements, cancellationToken), cancellationToken);

   ///<summary>What the database <paramref name="databaseName"/> holds besides its rows: what <see cref="QueriesSelectingTheCatalog"/> select.</summary>
   internal async Task<DatabaseCatalog> CatalogOfAsync(string databaseName, CancellationToken cancellationToken)
   {
      var lines = new List<string>();
      await InTheDatabaseAsync(databaseName, async connection =>
      {
         foreach(var query in QueriesSelectingTheCatalog) lines.AddRange(await LinesSelectedAsync(connection, query, cancellationToken).caf());
      }, cancellationToken).caf();
      return new DatabaseCatalog(lines);
   }

   ///<summary>Deletes every row of the database <paramref name="databaseName"/>, and restarts what numbers the rows where the engine does so<br/>
   /// cheaply, keeping its tables: far less work for the server than dropping and creating them.</summary>
   internal Task EmptyAsync(string databaseName, CancellationToken cancellationToken) =>
      InTheDatabaseAsync(databaseName, async connection =>
      {
         var tables = await LinesSelectedAsync(connection, SelectTheTables, cancellationToken).caf();
         var references = await ReferencesSelectedAsync(connection, cancellationToken).caf();
         await ExecuteEachAsync(connection, [..StatementsDeletingEveryRowOf(TablesReferencingOthersFirst(tables, references)), ..StatementsRestartingTheRowNumbers], cancellationToken).caf();
      }, cancellationToken);

   ///<summary>Runs <paramref name="work"/> on an open connection whose current database is <paramref name="databaseName"/>, which no other work<br/>
   /// of the service shares meanwhile.</summary>
   protected abstract Task InTheDatabaseAsync(string databaseName, Func<DbConnection, Task> work, CancellationToken cancellationToken);

   ///<summary>Queries that select a row for each object of the database they run in, and for each column, index and constraint of its tables,<br/>
   /// such that the same schema selects the same rows. Each is a query of its own, as are its columns, which the catalog joins, so that no<br/>
   /// engine needs to make one type or collation of what its catalog keeps in several.</summary>
   protected abstract IReadOnlyList<string> QueriesSelectingTheCatalog { get; }

   ///<summary>SQL that selects the name of every table of the database it runs in, quoted as a statement names it.</summary>
   protected abstract string SelectTheTables { get; }

   ///<summary>SQL that selects each foreign key of the database it runs in as two names, quoted as <see cref="SelectTheTables"/> quotes them:<br/>
   /// the table that references, and the table it references.</summary>
   protected abstract string SelectTheForeignKeys { get; }

   ///<summary>The statements that delete every row of <paramref name="tables"/>, which reference those after them, if any, not those before.</summary>
   protected virtual IReadOnlyList<string> StatementsDeletingEveryRowOf(IReadOnlyList<string> tables) => [..tables.Select(table => $"DELETE FROM {table}")];

   ///<summary>The statements that restart the numbering of the rows, as their identity columns or sequences give them, once the rows are deleted.</summary>
   protected abstract IReadOnlyList<string> StatementsRestartingTheRowNumbers { get; }

   ///<summary><paramref name="tables"/> ordered so that each table comes before every table it references: deleting their rows in that order<br/>
   /// deletes no row another references. A table that references itself is no matter: the engines that check a reference at the end of<br/>
   /// the statement check it once the statement has deleted every row.</summary>
   static IReadOnlyList<string> TablesReferencingOthersFirst(IReadOnlyList<string> tables, IReadOnlyList<(string Referencing, string Referenced)> references)
   {
      var referencedBy = references.Where(it => it.Referencing != it.Referenced).ToLookup(it => it.Referenced, it => it.Referencing);
      var ordered = new List<string>();
      var left = tables.ToHashSet(StringComparer.Ordinal);
      while(left.Count > 0)
      {
         var referencedByNoneLeft = left.Where(table => referencedBy[table].All(referencing => !left.Contains(referencing))).ToList();
         if(referencedByNoneLeft.Count == 0) throw new InvalidOperationException($"The foreign keys of these tables reference each other in a circle: {string.Join(", ", left)}.");
         ordered.AddRange(referencedByNoneLeft);
         left.ExceptWith(referencedByNoneLeft);
      }

      return ordered;
   }

   async Task<IReadOnlyList<(string Referencing, string Referenced)>> ReferencesSelectedAsync(DbConnection connection, CancellationToken cancellationToken)
   {
      using var command = CommandOn(connection, SelectTheForeignKeys);
      using var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
      var references = new List<(string, string)>();
      while(await reader.ReadAsync(cancellationToken).caf()) references.Add((reader.GetString(0), reader.GetString(1)));
      return references;
   }

   ///<summary>A line for each row <paramref name="sql"/> selects: its columns that aren't null, separated by a space.</summary>
   static async Task<IReadOnlyList<string>> LinesSelectedAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
   {
      using var command = CommandOn(connection, sql);
      using var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
      var lines = new List<string>();
      while(await reader.ReadAsync(cancellationToken).caf())
         lines.Add(string.Join(' ', Enumerable.Range(0, reader.FieldCount)
                                             .Where(column => !reader.IsDBNull(column))
                                             .Select(column => Convert.ToString(reader.GetValue(column), CultureInfo.InvariantCulture))));
      return lines;
   }

   ///<summary>Drops the database unless a connection to it is open: returns whether it no longer exists.</summary>
   internal abstract Task<bool> TryDropUnusedDatabaseAsync(string databaseName, CancellationToken cancellationToken);

   ///<summary>SQL that selects the name of every database on the instance.</summary>
   protected abstract string SelectTheNameOfEveryDatabase { get; }

   ///<summary>A new connection to the master database, from the driver's pool of the service's own connections there, which the server shows<br/>
   /// as the application <see cref="ApplicationNameOfTheServicesConnections"/>'s. So the service logs in a few times in its life, rather than<br/>
   /// for each statement: a password login to SQL Server 2025 costs the server about 200 ms of processor time.</summary>
   protected abstract DbConnection NewConnectionToTheMasterDatabase();

   ///<summary>The name the server shows the service's own connections by, but for the ownership connection's.</summary>
   protected const string ApplicationNameOfTheServicesConnections = "Compze.DbPool.Service";

   ///<summary>The names of the databases on the instance whose names start with <paramref name="prefix"/>.</summary>
   internal async Task<IReadOnlyList<string>> NamesOfDatabasesStartingWithAsync(string prefix, CancellationToken cancellationToken)
   {
      var connection = NewConnectionToTheMasterDatabase();
      await using(connection.caf())
      {
         await connection.OpenAsync(cancellationToken).caf();
         using var command = CommandOn(connection, SelectTheNameOfEveryDatabase);
         using var reader = await command.ExecuteReaderAsync(cancellationToken).caf();
         var names = new List<string>();
         while(await reader.ReadAsync(cancellationToken).caf()) names.Add(reader.GetString(0));
         return [..names.Where(name => name.StartsWith(prefix, StringComparison.Ordinal))];
      }
   }

   ///<summary>Runs <paramref name="sql"/> on the master database.</summary>
   protected async Task ExecuteOnMasterAsync(string sql, CancellationToken cancellationToken)
   {
      var connection = NewConnectionToTheMasterDatabase();
      await using(connection.caf()) await ExecuteAsync(connection, sql, cancellationToken).caf();
   }

   ///<summary>Runs <paramref name="sql"/> on <paramref name="connection"/>, which it opens.</summary>
   protected static async Task ExecuteAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
   {
      await connection.OpenAsync(cancellationToken).caf();
      using var command = CommandOn(connection, sql);
      await command.ExecuteNonQueryAsync(cancellationToken).caf();
   }

   ///<summary>Runs each of <paramref name="statements"/> as a command of its own on <paramref name="connection"/>, which is open, in their order.</summary>
   protected static async Task ExecuteEachAsync(DbConnection connection, IReadOnlyList<string> statements, CancellationToken cancellationToken)
   {
      foreach(var statement in statements)
      {
         using var command = CommandOn(connection, statement);
         await command.ExecuteNonQueryAsync(cancellationToken).caf();
      }
   }

   ///<summary>Runs <paramref name="sql"/> on the master database, and returns the number it selects.</summary>
   protected async Task<long> ScalarOnMasterAsync(string sql, CancellationToken cancellationToken)
   {
      var connection = NewConnectionToTheMasterDatabase();
      await using(connection.caf())
      {
         await connection.OpenAsync(cancellationToken).caf();
         using var command = CommandOn(connection, sql);
         return Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken).caf(), CultureInfo.InvariantCulture);
      }
   }

   static DbCommand CommandOn(DbConnection connection, string sql)
   {
      var command = connection.CreateCommand();
      command.CommandText = sql;
      command.CommandTimeout = (int)PatienceWithAStatement.TotalSeconds;
      return command;
   }
}
