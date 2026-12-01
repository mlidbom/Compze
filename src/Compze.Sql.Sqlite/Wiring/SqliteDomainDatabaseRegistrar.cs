using Compze.DependencyInjection.Abstractions;
using Compze.Abstractions.Configuration;
using Compze.DependencyInjection;
using Compze.Sql.Common._internal;
using Compze.Sql.Sqlite._internal;
using Microsoft.Data.Sqlite;
using DeclaredDatabase = Compze.Sql.Sqlite._private.SqliteDomainDatabase;

namespace Compze.Sql.Sqlite.Wiring;

public static class SqliteDomainDatabaseRegistrar
{
   ///<summary>Declares the domain database this endpoint joins: the sqlite database reached through<br/>
   /// <paramref name="connectionStringName"/> — the connection pool every sql layer the endpoint registers stores its data<br/>
   /// through. Each sql layer contributes its own schema, created before the database's first use.<br/>
   /// Its auxiliary databases, such as the type-id interner's, are reached through connection string names derived from<br/>
   /// <paramref name="connectionStringName"/>: Accounts.PeerRegistry and Accounts.TypeIdInterner for Accounts. So the container's<br/>
   /// <c>IConfigurationParameterProvider</c> gives a connection string for each of them too.</summary>
   ///<remarks>A transaction takes the database's connection as its one durable resource, whose commit is the transaction's decision: the<br/>
   /// database commits once every other participant of the transaction has prepared, and before any is told the outcome. So a<br/>
   /// transaction can't also hold another durable resource, such as another database's connection or a resource manager of your own.<br/>
   /// When that takes part first, the write to this database throws, saying so. When it takes part second, .NET refuses it itself:<br/>
   /// "Implicit distributed transactions have not been enabled".<br/>
   /// With distributed transactions enabled, the connection refuses to prepare a two-phase commit, and the transaction rolls back.<br/>
   /// Keep each database, and each other durable resource, in transactions of its own.</remarks>
   public static IComponentRegistrar SqliteDomainDatabase(this IComponentRegistrar registrar, string connectionStringName)
   {
      var database = Singleton.For<DeclaredDatabase>();
      registrar.Register(registrar.IsRegistered<PooledDatabaseConnectionStrings>()
         ? database.CreatedBy((PooledDatabaseConnectionStrings pooled) => DeclaredDatabase.ByConnectionStringName(connectionStringName, pooled.For<SqliteConnection>))
         : database.CreatedBy((IConfigurationParameterProvider configuration) => DeclaredDatabase.ByConnectionStringName(connectionStringName, name => configuration.GetString(name))));
      return RegisterConnectionPool(registrar);
   }

   ///<summary>Declares the domain database this endpoint joins: the sqlite database in <paramref name="databaseFile"/>, which<br/>
   /// sqlite creates at the database's first use if it doesn't exist, in a folder that must. Otherwise as<br/>
   /// <see cref="SqliteDomainDatabase(IComponentRegistrar, string)"/>, with no configuration to give a name a connection string.<br/>
   /// Its auxiliary databases, such as the type-id interner's, are files beside it, named with the auxiliary database's name before<br/>
   /// the extension: Accounts.PeerRegistry.sqlite and Accounts.TypeIdInterner.sqlite beside Accounts.sqlite. They belong to the<br/>
   /// database: back them up, move them and delete them together with its file.</summary>
   ///<remarks>The files are used as they are in a testing container too, rather than databases of the test database pool: a<br/>
   /// consumer's specification that gives each scenario a folder of its own needs no pool.</remarks>
   ///<remarks>A transaction takes the database's connection as its one durable resource, as the remarks of<br/>
   /// <see cref="SqliteDomainDatabase(IComponentRegistrar, string)"/> say: keep each database, and each other durable resource, in<br/>
   /// transactions of its own.</remarks>
   public static IComponentRegistrar SqliteDomainDatabase(this IComponentRegistrar registrar, FileInfo databaseFile) =>
      RegisterConnectionPool(registrar.Register(Singleton.For<DeclaredDatabase>().Instance(DeclaredDatabase.InFile(databaseFile))));

   static IComponentRegistrar RegisterConnectionPool(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<ISqliteConnectionPool>()
                                  .CreatedBy((DeclaredDatabase database) => ISqliteConnectionPool.CreateInstance(() => database.ConnectionString)));
}
