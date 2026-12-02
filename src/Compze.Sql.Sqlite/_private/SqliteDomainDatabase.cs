using Compze.Contracts;
using Compze.Sql.Sqlite._internal;
using Microsoft.Data.Sqlite;

namespace Compze.Sql.Sqlite._private;

///<summary>The SQLite domain database a container declares, which knows where it is, in a file or reached through a connection<br/>
/// string name, and where each of its auxiliary databases is. The container's connection pool for it,<br/>
/// <see cref="ISqliteConnectionPool"/>, is created from it, and so is the pool of each auxiliary database.</summary>
///<remarks>An <em>auxiliary database</em> is a database of a Compze component's own, beside the domain database, such as the<br/>
/// type-id interner's and the peer registry's. They commit outside the unit of work's transaction, and SQLite allows one writer per<br/>
/// database, so on SQLite they can't share the domain database. They belong to it all the same: the type-id interner's integers,<br/>
/// for one, mean something only together with the domain database whose rows store them. So no component is told where its<br/>
/// auxiliary database is: each asks the domain database, by the auxiliary database's name.</remarks>
abstract class SqliteDomainDatabase
{
   ///<summary>The domain database in <paramref name="databaseFile"/>, whose auxiliary databases are beside it.</summary>
   internal static SqliteDomainDatabase InFile(FileInfo databaseFile) => new InAFile(databaseFile);

   ///<summary>The domain database whose connection string <paramref name="connectionStringOfTheName"/> gives for<br/>
   /// <paramref name="connectionStringName"/>, from configuration or, in a testing container, from the test database pool, and<br/>
   /// whose auxiliary databases' connection strings it gives for the names derived from it.</summary>
   internal static SqliteDomainDatabase ByConnectionStringName(string connectionStringName, Func<string, string> connectionStringOfTheName) =>
      new ByAConnectionStringName(connectionStringName, connectionStringOfTheName);

   ///<summary>The domain database's connection string. A domain database declared by a connection string name looks it up at each<br/>
   /// call, so only once the connection pool's first use asks for it: the test database pool reserves its database then.</summary>
   internal abstract string ConnectionString { get; }

   ///<summary>The connection string of its auxiliary database <paramref name="auxiliaryDatabaseName"/>, such as "TypeIdInterner":<br/>
   /// the file beside its own, Accounts.TypeIdInterner.sqlite beside Accounts.sqlite, or the connection string of its own<br/>
   /// connection string name with the auxiliary database's name appended, Accounts.TypeIdInterner. Looked up at each call too.</summary>
   internal abstract string ConnectionStringOfItsAuxiliaryDatabase(string auxiliaryDatabaseName);

   sealed class InAFile : SqliteDomainDatabase
   {
      readonly FileInfo _databaseFile;

      internal InAFile(FileInfo databaseFile) => _databaseFile = databaseFile;

      internal override string ConnectionString => ConnectionStringOf(_databaseFile);

      internal override string ConnectionStringOfItsAuxiliaryDatabase(string auxiliaryDatabaseName) => ConnectionStringOf(FileOfItsAuxiliaryDatabase(auxiliaryDatabaseName));

      ///<summary>Beside the domain database's file, named with the auxiliary database's name before the extension, whatever it is.</summary>
      FileInfo FileOfItsAuxiliaryDatabase(string auxiliaryDatabaseName) =>
         new(Path.Combine(_databaseFile.DirectoryName._assert().NotNull(),
                          $"{Path.GetFileNameWithoutExtension(_databaseFile.Name)}.{auxiliaryDatabaseName}{_databaseFile.Extension}"));

      static string ConnectionStringOf(FileInfo databaseFile) => new SqliteConnectionStringBuilder { DataSource = databaseFile.FullName }.ConnectionString;
   }

   sealed class ByAConnectionStringName : SqliteDomainDatabase
   {
      readonly string _connectionStringName;
      readonly Func<string, string> _connectionStringOfTheName;

      internal ByAConnectionStringName(string connectionStringName, Func<string, string> connectionStringOfTheName)
      {
         _connectionStringName = connectionStringName;
         _connectionStringOfTheName = connectionStringOfTheName;
      }

      internal override string ConnectionString => _connectionStringOfTheName(_connectionStringName);

      internal override string ConnectionStringOfItsAuxiliaryDatabase(string auxiliaryDatabaseName) => _connectionStringOfTheName($"{_connectionStringName}.{auxiliaryDatabaseName}");
   }
}
