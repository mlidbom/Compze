using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.Configuration;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>A pure client in its own container using the active matrix case's wire format and client transport.</summary>
public static class CurrentTestsTypermediaClient
{
   //review-naming: CurrentTestsTypermediaClient connects the production client for one matrix case.
   public static async Task<TypermediaClient> ConnectToAsync(EndpointAddress endpointAddress, Action<IComponentRegistrar> declareRequiredTypeMappings)
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      var builder = components.DiContainer.CreateTestingContainerBuilder();
      builder.Registrar.JSonAppConfigFileConfigurationParameterProvider();
      var client = TypermediaClient.Build(builder, configure =>
      {
         components.Serializer.ConfigureClient(configure);
         configure.ConfigureTransport(registrar => components.Transport.RegisterClientTransport(registrar)).DeclareRequiredTypeMappings(declareRequiredTypeMappings);
      });
      try
      {
         await client.ConnectAsync(endpointAddress).caf();
         return client;
      }
      catch
      {
         await client.DisposeAsync().caf();
         throw;
      }
   }
}
