using Compze.Tests.Infrastructure.Matrix;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Typermedia.Client;
using Compze.Internals.Testing;

namespace Compze.Tessaging.Tests.Infrastructure.Matrix;

///<summary>A pure client in its own container using the active matrix case's client transport.</summary>
public static class MatrixTypermediaClient
{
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
      var transport = TestEnv.Transport;
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      return TypermediaClient.Build(builder, configure =>
      {
         configure.ConfigureTransport(registrar => transport.RegisterClientTransport(registrar)).DeclareRequiredTypeMappings(declareRequiredTypeMappings);
      });
   }
}
