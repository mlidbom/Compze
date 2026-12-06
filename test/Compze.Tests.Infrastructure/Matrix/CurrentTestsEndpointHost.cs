using Compze.DependencyInjection.Abstractions;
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

   ///<summary>Builds and owns a root whose test databases each have one pooled connection, and whose endpoints create their tables, as<br/>
   /// production does: a second writer can complete only after the first released it.</summary>
   public static TestingEndpointHost CreateWithOneConnectionPerDatabase()
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      var builder = components.DiContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsSerializersIfNotClonedContainer();
      components.SqlLayer.RegisterDbPoolWithOneConnectionPerDatabase(builder.Registrar, TestDatabaseSchemas.CreatedByTheirUsers);
      return TestingEndpointHost.Create(builder, registrar => components.Transport.RegisterEndpointTransport(registrar), PersistenceFor(components.SqlLayer));
   }

   static Action<ExactlyOnceEndpointBuilder> PersistenceFor(SqlLayer layer) =>
      TestingEndpointHost.DatabaseByEndpointId((registrar, name) => layer.DeclareDatabase(registrar, name),
                                                   registrar => layer.RegisterEndpointLayers(registrar));
}
