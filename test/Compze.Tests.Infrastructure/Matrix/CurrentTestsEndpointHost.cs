using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Captures the active matrix case when the host is created. Endpoints built later use the same choices.</summary>
public static class CurrentTestsEndpointHost
{
   //review-naming: CurrentTestsEndpointHost composes the testing host for one matrix case.
   public static TestingEndpointHost Create()
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      var builder = components.DiContainer.CreateTestingContainerBuilder();
      components.Serializer.RegisterSerializers(builder.Registrar);
      components.SqlLayer.RegisterDbPool(builder.Registrar);
      return TestingEndpointHost.Create(builder, r => components.Transport.RegisterEndpointTransport(r), PersistenceFor(components.SqlLayer));
   }

   public static TestingEndpointHost Create(IDependencyInjectionContainer rootContainer)
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      return TestingEndpointHost.Create(rootContainer, r => components.Transport.RegisterEndpointTransport(r), PersistenceFor(components.SqlLayer));
   }

   static Action<ExactlyOnceEndpointBuilder> PersistenceFor(SqlLayer layer) =>
      endpoint => endpoint.ConfigurePersistence(r => layer.RegisterPersistence(r, endpoint.Configuration.Id.ToString()));
}
