using Compze.DependencyInjection.Abstractions;
using Compze.Hosting.Configuration;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>A pure client in its own container using the active matrix case's client transport.</summary>
public static class CurrentTestsTypermediaClient
{
   //review-naming: CurrentTestsTypermediaClient connects the production client for one matrix case.
   public static async Task<TypermediaClient> ConnectToAsync(EndpointAddress endpointAddress, Action<IComponentRegistrar> declareRequiredTypeMappings)
   {
      var client = Build(declareRequiredTypeMappings);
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

   ///<summary>The client, connected to no endpoint yet.</summary>
   public static TypermediaClient Build(Action<IComponentRegistrar> declareRequiredTypeMappings)
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      var builder = components.DiContainer.CreateTestingContainerBuilder();
      builder.Registrar.JSonAppConfigFileConfigurationParameterProvider();
      return TypermediaClient.Build(builder, configure =>
      {
         configure.SystemTextJsonSerializer();
         configure.ConfigureTransport(registrar => components.Transport.RegisterClientTransport(registrar)).DeclareRequiredTypeMappings(declareRequiredTypeMappings);
      });
   }
}
