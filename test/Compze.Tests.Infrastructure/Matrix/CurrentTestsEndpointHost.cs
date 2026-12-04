using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection;
using Compze.Abstractions.Configuration;
using System.Data.Common;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Captures the active matrix case when the host is created. Endpoints built later use the same choices.</summary>
public static class CurrentTestsEndpointHost
{
   //review-naming: CurrentTestsEndpointHost composes the testing host for one matrix case.
   ///<summary>Builds and owns a root configured for every endpoint of this matrix case.</summary>
   public static TestingEndpointHost Create()
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      var builder = components.DiContainer.CreateTestingContainerBuilder();
      components.Serializer.RegisterSerializers(builder.Registrar);
      components.SqlLayer.RegisterDbPool(builder.Registrar);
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
      components.Serializer.RegisterSerializers(builder.Registrar);
      builder.Registrar.Register(Singleton.For<IConfigurationParameterProvider>().Instance(
         new SingleConnectionDatabases(reservationRoot.RootResolver.Resolve<global::Compze.DbPool.DbPool>())));
      return TestingEndpointHost.Create(builder, registrar => components.Transport.RegisterEndpointTransport(registrar), PersistenceFor(components.SqlLayer));
   }

   sealed class SingleConnectionDatabases(global::Compze.DbPool.DbPool reservations) : IConfigurationParameterProvider
   {
      public string GetString(string parameterName, string? valueIfMissing = null)
      {
         var settings = new DbConnectionStringBuilder { ConnectionString = reservations.ConnectionStringFor(parameterName) };
         settings["Max Pool Size"] = 1;
         return settings.ConnectionString;
      }
   }

   static Action<ExactlyOnceEndpointBuilder> PersistenceFor(SqlLayer layer) =>
      TestingEndpointHost.DatabaseByEndpointId((registrar, name) => layer.DeclareDatabase(registrar, name),
                                                   registrar => layer.RegisterEndpointLayers(registrar));
}
