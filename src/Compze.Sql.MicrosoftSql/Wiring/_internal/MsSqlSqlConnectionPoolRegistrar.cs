using Compze.Sql.Common._internal;
using Microsoft.Data.SqlClient;
using Compze.Abstractions.Configuration;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.MicrosoftSql._internal;

namespace Compze.Sql.MicrosoftSql.Wiring._internal;

static class MsSqlSqlConnectionPoolRegistrar
{
   public interface ITestingRegistrar
   {
      public IComponentRegistrar Register(string connectionStringName);
   }

   public static IComponentRegistrar MsSqlConnectionPool(this IComponentRegistrar registrar, string connectionStringName)
   {
      if(registrar.IsRegistered<PooledDatabaseConnectionStrings>())
         return registrar.Register(Singleton.For<IMsSqlConnectionPool>()
                                            .CreatedBy((PooledDatabaseConnectionStrings pooled) =>
                                                          IMsSqlConnectionPool.CreateInstance(() => pooled.For<SqlConnection>(connectionStringName))));

      if(registrar.TryGetTestingRegistrar<ITestingRegistrar>() is {} testingRegistrar)
      {
         return testingRegistrar.Register(connectionStringName);
      } else
      {
         return registrar.Register(
            Singleton.For<IMsSqlConnectionPool>()
                     .CreatedBy((IConfigurationParameterProvider configurationParameterProvider) => IMsSqlConnectionPool.CreateInstance(configurationParameterProvider.GetString(connectionStringName))));
      }
   }
}
