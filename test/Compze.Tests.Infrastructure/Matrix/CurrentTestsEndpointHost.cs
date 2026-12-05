using Compze.DbPool;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection;
using Compze.Abstractions.Configuration;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Sql.Testing;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Captures the active matrix case when the host is created. Endpoints built later use the same choices.</summary>
public static class CurrentTestsEndpointHost
{
   //review-naming: CurrentTestsEndpointHost composes the testing host for one matrix case.
   ///<summary>Builds and owns a root configured for every endpoint of this matrix case.</summary>
   ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does: the<br/>
   /// specifications of production's schema creation do the latter.</param>
   public static TestingEndpointHost Create(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool)
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      var builder = components.DiContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer();
      components.SqlLayer.RegisterDbPool(builder.Registrar, schemas);
      return TestingEndpointHost.Create(builder, registrar => components.Transport.RegisterEndpointTransport(registrar), PersistenceFor(components.SqlLayer));
   }

   ///<summary>Reuses a caller-owned root across hosts with the active row's transport and persistence.</summary>
   public static TestingEndpointHost Create(IDependencyInjectionContainer rootContainer)
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      return TestingEndpointHost.Create(rootContainer, registrar => components.Transport.RegisterEndpointTransport(registrar), PersistenceFor(components.SqlLayer));
   }

   ///<summary>Uses the supplied root's database reservations with a single pooled domain connection per server database.
   /// SQLite uses its ordinary single-writer database. A second writer can complete only after the first released it.</summary>
   public static TestingEndpointHost CreateWithOneConnectionPerServerDatabase(IDependencyInjectionContainer reservationRoot)
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      if(components.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory) return Create(reservationRoot);

      var builder = components.DiContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer();
      builder.Registrar.Register(Singleton.For<IConfigurationParameterProvider>().Instance(
         new SingleConnectionDatabases(components.SqlLayer, reservationRoot.RootResolver.Resolve<global::Compze.DbPool.IDbPool>())));
      return TestingEndpointHost.Create(builder, registrar => components.Transport.RegisterEndpointTransport(registrar), PersistenceFor(components.SqlLayer));
   }

   sealed class SingleConnectionDatabases(SqlLayer layer, global::Compze.DbPool.IDbPool reservations) : IConfigurationParameterProvider
   {
      readonly SqlLayer _layer = layer;
      readonly global::Compze.DbPool.IDbPool _reservations = reservations;

      public string GetString(string parameterName, string? valueIfMissing = null)
      {
         var connectionString = _reservations.ConnectionStringFor(parameterName);
         return _layer switch
         {
            SqlLayer.MsSql => new SqlConnectionStringBuilder(connectionString) { MinPoolSize = 0, MaxPoolSize = 1 }.ConnectionString,
            SqlLayer.PgSql => new NpgsqlConnectionStringBuilder(connectionString) { MinPoolSize = 0, MaxPoolSize = 1 }.ConnectionString,
            SqlLayer.MySql => new MySqlConnectionStringBuilder(connectionString) { MinimumPoolSize = 0, MaximumPoolSize = 1 }.ConnectionString,
            _ => throw new ArgumentOutOfRangeException(nameof(_layer))
         };
      }
   }

   static Action<ExactlyOnceEndpointBuilder> PersistenceFor(SqlLayer layer) =>
      TestingEndpointHost.DatabaseByEndpointId((registrar, name) => layer.DeclareDatabase(registrar, name),
                                                   registrar => layer.RegisterEndpointLayers(registrar));
}
