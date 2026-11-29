using Microsoft.Data.Sqlite;

namespace Compze.Sql.Sqlite._internal;

///<summary>The SQLite domain database a container declares, which knows where it is: in a file, or reached through a<br/>
/// connection string name. The container's connection pool for it, <see cref="ISqliteConnectionPool"/>, is created from it.</summary>
abstract class DeclaredSqliteDomainDatabase
{
   //wip: Named DeclaredSqliteDomainDatabase only until the public class Compze.Sql.Sqlite.SqliteDomainDatabase is gone, in the
   //   next increment of src/Compze.Sql.Sqlite/dev_docs/WIP/the-domain-database-owns-its-auxiliary-databases.md: then it takes that name.

   ///<summary>The domain database in <paramref name="databaseFile"/>.</summary>
   internal static DeclaredSqliteDomainDatabase InFile(FileInfo databaseFile) => new InAFile(databaseFile);

   ///<summary>The domain database whose connection string <paramref name="connectionStringOfTheName"/> gives for<br/>
   /// <paramref name="connectionStringName"/>: from configuration, or from the test database pool in a testing container.</summary>
   internal static DeclaredSqliteDomainDatabase ByConnectionStringName(string connectionStringName, Func<string, string> connectionStringOfTheName) =>
      new ByAConnectionStringName(connectionStringName, connectionStringOfTheName);

   ///<summary>The domain database's connection string. A domain database declared by a connection string name looks it up at each<br/>
   /// call, so only once the connection pool's first use asks for it: the test database pool reserves its database then.</summary>
   internal abstract string ConnectionString { get; }

   sealed class InAFile : DeclaredSqliteDomainDatabase
   {
      readonly FileInfo _databaseFile;

      internal InAFile(FileInfo databaseFile) => _databaseFile = databaseFile;

      internal override string ConnectionString => new SqliteConnectionStringBuilder { DataSource = _databaseFile.FullName }.ConnectionString;
   }

   sealed class ByAConnectionStringName : DeclaredSqliteDomainDatabase
   {
      readonly string _connectionStringName;
      readonly Func<string, string> _connectionStringOfTheName;

      internal ByAConnectionStringName(string connectionStringName, Func<string, string> connectionStringOfTheName)
      {
         _connectionStringName = connectionStringName;
         _connectionStringOfTheName = connectionStringOfTheName;
      }

      internal override string ConnectionString => _connectionStringOfTheName(_connectionStringName);
   }
}
