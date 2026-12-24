using Compze.Tests.Infrastructure.Matrix;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia.Client;
using Compze.Internals.Testing;

namespace Compze.Tests.Infrastructure.Endpoints;

///<summary>A pure client in its own container using the active matrix case's client transport.</summary>
public static class MatrixTypermediaClient
{
   ///<summary>A client of the endpoint at <paramref name="endpointAddress"/>. Its first call finds the endpoint, so that call is the one that fails if nothing listens there.</summary>
   public static TypermediaClient Build(EndpointAddress endpointAddress, Action<IComponentRegistrar> declareRequiredTypeMappings)
   {
      var transport = TestEnv.Transport;
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      return TypermediaClient.Build(builder, IEndpointRegistry.FromAddresses(endpointAddress), configure =>
      {
         configure.ConfigureTransport(registrar => transport.RegisterClientTransport(registrar)).DeclareRequiredTypeMappings(declareRequiredTypeMappings);
      });
   }
}
