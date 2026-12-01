using Compze.Sql.Common._internal;
using Npgsql;
using Compze.Abstractions.Configuration;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.PostgreSql._internal;

namespace Compze.Sql.PostgreSql.Wiring._internal;

static class PgSqlConnectionPoolRegistrar
{
   public interface ITestingRegistrar
   {
      public IComponentRegistrar Register(string connectionStringName);
   }

   public static IComponentRegistrar PgSqlConnectionPoolIfNotAlreadyRegistered(this IComponentRegistrar registrar, string connectionStringName)
   {
      if(registrar.IsRegistered<PooledDatabaseConnectionStrings>())
         return registrar.Register(Singleton.For<IPgSqlConnectionPool>()
                                            .CreatedBy((PooledDatabaseConnectionStrings pooled) =>
                                                          IPgSqlConnectionPool.CreateInstance1(() => pooled.For<NpgsqlConnection>(connectionStringName))));

      if(registrar.TryGetTestingRegistrar<ITestingRegistrar>() is {} testingRegistrar)
      {
         return testingRegistrar.Register(connectionStringName);
      } else
      {
         registrar.PgSqlProductionConnectionPool(connectionStringName);
      }

      return registrar;
   }

   public static IComponentRegistrar PgSqlProductionConnectionPool(this IComponentRegistrar registrar, string connectionStringName) =>
      registrar.Register(
         Singleton.For<IPgSqlConnectionPool>()
                  .CreatedBy((IConfigurationParameterProvider configurationParameterProvider) => IPgSqlConnectionPool.CreateInstance(configurationParameterProvider.GetString(connectionStringName))));
}
