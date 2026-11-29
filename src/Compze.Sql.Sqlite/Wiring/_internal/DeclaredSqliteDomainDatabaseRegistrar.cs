using Compze.Abstractions.Configuration;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Sqlite._internal;

namespace Compze.Sql.Sqlite.Wiring._internal;

///<summary>Registers the <see cref="DeclaredSqliteDomainDatabase"/> a container declares, and the connection pool every SQL layer<br/>
/// stores its data through, <see cref="ISqliteConnectionPool"/>, created from it.</summary>
static class DeclaredSqliteDomainDatabaseRegistrar
{
   ///<summary>Implemented by the testing infrastructure: registers a domain database declared by a connection string name that takes<br/>
   /// its connection string from the test database pool, rather than from configuration.</summary>
   public interface ITestingRegistrar
   {
      public IComponentRegistrar RegisterByConnectionStringName(string connectionStringName);
   }

   extension(IComponentRegistrar @this)
   {
      ///<summary>Declares the domain database in <paramref name="databaseFile"/>, in a testing container too.</summary>
      internal IComponentRegistrar DeclaredSqliteDomainDatabaseInFile(FileInfo databaseFile) =>
         @this.Register(Singleton.For<DeclaredSqliteDomainDatabase>().Instance(DeclaredSqliteDomainDatabase.InFile(databaseFile)))
              .TheDomainDatabasesConnectionPool();

      ///<summary>Declares the domain database reached through <paramref name="connectionStringName"/>: its connection string comes from<br/>
      /// the container's <see cref="IConfigurationParameterProvider"/>, or in a testing container from the test database pool.</summary>
      internal IComponentRegistrar DeclaredSqliteDomainDatabaseByConnectionStringName(string connectionStringName)
      {
         if(@this.TryGetTestingRegistrar<ITestingRegistrar>() is {} testingRegistrar)
            testingRegistrar.RegisterByConnectionStringName(connectionStringName);
         else
            @this.Register(Singleton.For<DeclaredSqliteDomainDatabase>()
                                    .CreatedBy((IConfigurationParameterProvider configuration) =>
                                                  DeclaredSqliteDomainDatabase.ByConnectionStringName(connectionStringName, name => configuration.GetString(name))));

         return @this.TheDomainDatabasesConnectionPool();
      }

      ///<summary>Whether this is a testing container's registrar, whose domain databases declared by a connection string name are<br/>
      /// databases of the test database pool.</summary>
      internal bool IsATestingContainersRegistrar => @this.TryGetTestingRegistrar<ITestingRegistrar>() is not null;

      IComponentRegistrar TheDomainDatabasesConnectionPool() =>
         @this.Register(Singleton.For<ISqliteConnectionPool>()
                                 .CreatedBy((DeclaredSqliteDomainDatabase domainDatabase) => ISqliteConnectionPool.CreateInstance(() => domainDatabase.ConnectionString)));
   }
}
